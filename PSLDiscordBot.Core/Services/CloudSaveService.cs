using PSLDiscordBot.Core.Services.Exceptions;

namespace PSLDiscordBot.Core.Services;

public class CloudSaveService
{
	public CloudSaveService()
	{

	}

	/// <summary>
	/// Throwing version of <see cref="TryGetAsync(UserData, int)"/>; does not handle wrong account mode.
	/// </summary>
	/// <param name="save">The cloud save token to read from.</param>
	/// <param name="index">The save index to load.</param>
	/// <returns>The loaded cloud save context.</returns>
	/// <exception cref="SaveSourceUnavailableException">Thrown when the cloud account has no saves.</exception>
	public async Task<SaveContext> GetAsync(Save save, int index)
	{
		List<SaveInfo> rawSaves = (await save.GetSaveInfoFromCloudAsync()).Results;
		if (rawSaves.Count == 0)
			throw new SaveSourceUnavailableException(SaveSourceUnavailableReason.NoCloudSaves);

		return await save.GetSaveContextAsync(index);
	}
	public async Task<(SaveContext? Save, Exception? Exception)> TryGetAsync(UserData userData, int index = 0)
	{
		if (userData.IsLocal)
			return (null, new SaveSourceUnavailableException(SaveSourceUnavailableReason.WrongAccountMode));

		try
		{
			return (await this.GetAsync(userData.SaveCache, index), null);
		}
		catch (Exception ex)
		{
			return (null, ex);
		}
	}
}
