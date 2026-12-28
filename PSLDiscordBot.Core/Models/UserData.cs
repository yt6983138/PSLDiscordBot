using ExpressiveSharp;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using System.ComponentModel.DataAnnotations.Schema;
using System.Diagnostics.CodeAnalysis;

namespace PSLDiscordBot.Core.Models;

[PrimaryKey(nameof(UserId))]
public class UserData
{
	public ulong UserId { get; set; }

	/// <summary>
	/// Cloud session token. Null means no cloud binding (for example, a local-only account).
	/// </summary>
	public string? Token
	{
		get;
		set
		{
			field = value;
			this.SaveCache = null;
		}
	}

	public string ShowFormat { get; set; }
	public int TOSAgreementLevel { get; set; }
	public bool PublicVisibility { get; set; }

	public AccountMode AccountMode { get; set; }

	/// <summary>
	/// by checking if token is empty or null.
	/// </summary>
	[NotMapped]
	public bool HasCloudBinding => !string.IsNullOrEmpty(this.Token);

	/// <summary>
	/// Legacy flag (<see cref="AccountMode.International"/> bit): the binding was made for the discontinued
	/// international service. It cannot be set anymore; <see cref="BindChinaCloud"/> clears it.
	/// </summary>
	[NotMapped]
	public bool IsInternational => this.AccountMode.HasFlag(AccountMode.International);

	/// <summary>
	/// Local mode (<see cref="AccountMode.Local"/> bit). Only this bit changes; the other bits are kept.
	/// </summary>
	[NotMapped]
	public bool IsLocal
	{
		get => this.AccountMode.HasFlag(AccountMode.Local);
		set => this.AccountMode = value ? this.AccountMode | AccountMode.Local : this.AccountMode & ~AccountMode.Local;
	}

	// TODO: move all raw comparasion to this method
	[Expressive]
	public bool AgreedTOS(int currentTOSAgreementLevel) => this.TOSAgreementLevel >= currentTOSAgreementLevel;
	[Expressive]
	public bool AgreedTOS(Config config) => this.AgreedTOS(config.CurrentTOSAgreementLevel);

	[Expressive(AllowBlockBody = true)]
	public bool CanBeShownPublicly(int currentTOSAgreementLevel)
	{
		return this.AgreedTOS(currentTOSAgreementLevel)
			&& this.PublicVisibility
			&& (this.AccountMode.HasFlag(AccountMode.Local) || !this.AccountMode.HasFlag(AccountMode.International));
	}
	[Expressive]
	public bool CanBeShownPublicly(Config config) => this.CanBeShownPublicly(config.CurrentTOSAgreementLevel);

	[NotMapped]
	[JsonIgnore]
	[AllowNull]
	public Save SaveCache
	{
		get
		{
			if (this.Token is null)
				throw new InvalidOperationException("This user has no cloud binding.");
			// also applies in local mode, where the retained binding is still an international one
			if (this.IsInternational)
				throw new InvalidOperationException("The international cloud save service is discontinued.");
			return field ??= new(this.Token, false);
		}
		private set;
	}

	public UserData(ulong userId, string? token, int tosAgreementLevel, bool publicVisibility, string showFormat = ".00")
	{
		this.Token = token;
		this.UserId = userId;
		this.ShowFormat = showFormat;
		this.TOSAgreementLevel = tosAgreementLevel;
		this.PublicVisibility = publicVisibility;
	}
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
	private UserData() { }
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.

	/// <summary>
	/// Replaces the cloud binding with a China one, clearing the legacy international flag. Local mode is not changed.
	/// </summary>
	public void BindChinaCloud(string? token)
	{
		this.Token = token; // also drops the cached client
		this.AccountMode &= ~AccountMode.International;
	}

	public virtual UserData ShallowCopy()
	{
		UserData copy = (UserData)this.MemberwiseClone();
		// never share the mutable cached client between the original and the copy
		copy.SaveCache = null;
		return copy;
	}
}
