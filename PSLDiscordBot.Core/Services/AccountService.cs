using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using PSLDiscordBot.Analyzer.AsyncEventHelper;

namespace PSLDiscordBot.Core.Services;

public partial class AccountService
{
	private readonly DataBaseService _dataBaseService;
	private readonly ILogger<AccountService> _logger;

	/// <summary>
	/// Raised after a committed account deletion. The argument is the affected user ID.
	/// </summary>
	[GenerateAsyncEvent]
	public partial event AsyncEventHandler<ulong>? OnAccountDeleted;

	public AccountService(DataBaseService dataBaseService, ILogger<AccountService> logger)
	{
		this._dataBaseService = dataBaseService;
		this._logger = logger;
	}

	/// <summary>
	/// Starts or resumes local mode. An absent user is registered with <paramref name="tosAgreementLevel"/>; an existing
	/// row keeps its preferences, consent, and cloud binding. The default local collection is created only when none exists,
	/// using <paramref name="initialNickname"/>. An existing leaderboard entry is kept until the next refresh. Runs in one explicit transaction.
	/// </summary>
	public async Task StartLocalAsync(ulong userId, int tosAgreementLevel, string initialNickname)
	{
		using DataBaseService.DbDataRequester requester = this._dataBaseService.NewRequester();
		await using IDbContextTransaction transaction = await requester.Database.BeginTransactionAsync();

		UserData? userData = await requester.GetUserDataDirectlyAsync(userId);
		userData ??= new UserData(userId, null, false, tosAgreementLevel, false);
		userData.IsLocal = true;
		await requester.AddOrReplaceUserDataAsync(userData);

		if (!await requester.HasLocalSaveAsync(userId))
		{
			await requester.UpsertLocalSaveAsync(CreateDefaultLocalSaveEntity(userId, initialNickname));
		}

		await requester.SaveChangesAsync();
		await transaction.CommitAsync();
	}

	/// <summary>
	/// Creates the default local collection for <paramref name="userId"/> only when none exists. Changes no <see cref="UserData"/>
	/// field and raises no event. Runs in one explicit transaction.
	/// </summary>
	public async Task EnsureLocalSaveAsync(ulong userId, string initialNickname)
	{
		using DataBaseService.DbDataRequester requester = this._dataBaseService.NewRequester();
		await using IDbContextTransaction transaction = await requester.Database.BeginTransactionAsync();

		if (!await requester.HasLocalSaveAsync(userId))
		{
			await requester.UpsertLocalSaveAsync(CreateDefaultLocalSaveEntity(userId, initialNickname));
		}

		await requester.SaveChangesAsync();
		await transaction.CommitAsync();
	}

	/// <summary>
	/// Switches an existing user back to cloud mode without fetching. The retained binding and local data are kept.
	/// </summary>
	/// <returns>False when the user has no retained cloud binding; nothing changes.</returns>
	public async Task<bool> UseCloudAsync(ulong userId)
	{
		using DataBaseService.DbDataRequester requester = this._dataBaseService.NewRequester();
		await using IDbContextTransaction transaction = await requester.Database.BeginTransactionAsync();

		UserData? userData = await requester.GetUserDataDirectlyAsync(userId);
		if (userData is null || !userData.HasCloudBinding)
			return false;

		userData.IsLocal = false;
		await requester.AddOrReplaceUserDataAsync(userData);

		await requester.SaveChangesAsync();
		await transaction.CommitAsync();
		return true;
	}

	/// <summary>
	/// Activates an authenticated cloud binding. An existing row keeps its preferences, consent, and local collection;
	/// only the token, region, and mode change. An absent row is registered from <paramref name="authenticated"/>.
	/// </summary>
	public async Task ActivateCloudAsync(UserData authenticated)
	{
		using DataBaseService.DbDataRequester requester = this._dataBaseService.NewRequester();
		await using IDbContextTransaction transaction = await requester.Database.BeginTransactionAsync();

		UserData? userData = await requester.GetUserDataDirectlyAsync(authenticated.UserId);
		if (userData is null)
		{
			userData = authenticated;
		}
		else
		{
			userData.Token = authenticated.Token;
			userData.IsInternational = authenticated.IsInternational;
		}
		userData.IsLocal = false;
		await requester.AddOrReplaceUserDataAsync(userData);

		await requester.SaveChangesAsync();
		await transaction.CommitAsync();
	}

	/// <summary>
	/// Deletes the user, preference, leaderboard, and local rows (including dormant local data) in one transaction.
	/// Repeating the call after deletion is harmless.
	/// </summary>
	public async Task DeleteAccountAsync(ulong userId)
	{
		using DataBaseService.DbDataRequester requester = this._dataBaseService.NewRequester();
		await using IDbContextTransaction transaction = await requester.Database.BeginTransactionAsync();

		await requester.DeleteLocalSaveAsync(userId);
		await requester.MiscData.Where(x => x.UserId == userId).ExecuteDeleteAsync();
		await requester.UserData.Where(x => x.UserId == userId).ExecuteDeleteAsync();

		await transaction.CommitAsync();

		await this._asyncEvent_OnAccountDeleted.TryInvokeSequential(this, userId,
			ex =>
			{
				this._logger.LogError(ex, $"An {nameof(this._asyncEvent_OnAccountDeleted)} subscriber threw for user {{id}}", userId);
				return Task.CompletedTask;
			});
	}

	private static LocalSaveEntity CreateDefaultLocalSaveEntity(ulong userId, string initialNickname)
	{
		using MemoryStream stream = new();
		byte formatVersion;
		using (BinaryWriter writer = new(stream))
		{
			new LocalSaveData { PlayerInfo = { NickName = initialNickname } }.Serialize(writer, out formatVersion);
		}
		return new(userId, formatVersion, stream.ToArray());
	}
}
