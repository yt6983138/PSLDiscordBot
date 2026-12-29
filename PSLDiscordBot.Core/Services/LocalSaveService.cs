using PSLDiscordBot.Core.Models.LocalImport;
using PSLDiscordBot.Core.Services.Exceptions;

namespace PSLDiscordBot.Core.Services;

/// <summary>
/// Whole-row persistence for local save collections. Each operation uses its own requester, so loaded
/// <see cref="LocalSaveData"/> objects never retain a DbContext.
/// </summary>
public sealed class LocalSaveService
{
	private readonly DataBaseService _dataBaseService;

	public LocalSaveService(DataBaseService dataBaseService)
	{
		this._dataBaseService = dataBaseService;
	}

	public async Task<LocalSaveData> LoadAsync(ulong userId, DataBaseService.DbDataRequester? requester = null)
	{
		return await this.TryLoadAsync(userId, requester)
			?? throw new SaveSourceUnavailableException(SaveSourceUnavailableReason.LocalSaveMissing);
	}
	/// <summary>
	/// Loads and parses the complete local collection for a user, or returns <see langword="null"/> when no local row exists.
	/// </summary>
	public async Task<LocalSaveData?> TryLoadAsync(ulong userId, DataBaseService.DbDataRequester? requester = null)
	{
		bool shouldDispose = requester is null;

		requester ??= this._dataBaseService.NewRequester();
		LocalSaveEntity? entity;
		try
		{
			entity = await requester.GetLocalSaveAsync(userId);
		}
		finally
		{
			if (shouldDispose) requester.Dispose();
		}

		if (entity is null)
			return null;

		using MemoryStream stream = new(entity.Data);
		using BinaryReader reader = new(stream);
		LocalSaveData save = LocalSaveData.FromReader(reader, entity.FormatVersion);
		save.Bind(this, userId, entity.CreatedAtUtc, entity.ModifiedAtUtc);
		return save;
	}

	public async Task<LocalSaveEntity> UpsertAsync(LocalSaveEntity entity)
	{
		using DataBaseService.DbDataRequester requester = this._dataBaseService.NewRequester();
		LocalSaveEntity persisted = await requester.UpsertLocalSaveAsync(entity);
		await requester.SaveChangesAsync();
		return persisted;
	}

	public async Task<(LocalSaveData? Save, Exception? Exception)> TryGetAsync(UserData userData)
	{
		if (!userData.IsLocal)
			return (null, new SaveSourceUnavailableException(SaveSourceUnavailableReason.WrongAccountMode));

		try
		{
			return (await this.LoadAsync(userData.UserId), null);
		}
		catch (Exception ex)
		{
			return (null, ex);
		}
	}
	/// <summary>
	/// Commits a prepared import as the complete new local payload (last write wins); the current content is not merged.
	/// Only the current row's dates are kept from the load. Returns false without saving when the content is unchanged.
	/// </summary>
	public async Task<bool> SaveIfChangedAsync(StagedLocalImport prepared)
	{
		LocalSaveData current = await this.LoadAsync(prepared.UserId);
		if (SerializeLocalSave(current).SequenceEqual(SerializeLocalSave(prepared.Snapshot)))
			return false;

		prepared.Snapshot.Bind(this, prepared.UserId, current.CreationTimeUtc, current.ModificationTimeUtc);
		await prepared.Snapshot.SaveAsync();
		return true;
	}
	private static byte[] SerializeLocalSave(LocalSaveData save)
	{
		byte[] payload;
		byte objectVersion;
		using (MemoryStream stream = new())
		{
			using (BinaryWriter writer = new(stream))
			{
				save.Serialize(writer, out objectVersion);
			}
			payload = stream.ToArray();
		}

		return [objectVersion, .. payload];
	}
}