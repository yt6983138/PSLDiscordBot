using BitFaster.Caching;
using BitFaster.Caching.Lru;

namespace PSLDiscordBot.Core.Services;

public class LargeImageCoolDownService
{
	private readonly IOptions<Config> _config;
	private readonly ICache<ulong, DateTime> _cache;

	public LargeImageCoolDownService(IOptions<Config> config)
	{
		this._config = config;
		this._cache = new ConcurrentLruBuilder<ulong, DateTime>()
			.WithExpireAfterWrite(config.Value.GetPhotoCoolDown)
			.WithCapacity(1024)
			.Build();
	}

	/// <summary>
	/// cool down using get photo cool down duration in config
	/// </summary>
	/// <param name="userId"></param>
	public void Set(ulong userId)
	{
		this._cache.AddOrUpdate(userId, DateTime.UtcNow + this._config.Value.GetPhotoCoolDown);
	}
	/// <summary>
	/// 
	/// </summary>
	/// <param name="userId"></param>
	/// <param name="coolDownUntil">UTC</param>
	/// <returns></returns>
	public bool IsInCooldown(ulong userId, out DateTime coolDownUntil)
	{
		bool flag = this._cache.TryGet(userId, out coolDownUntil);
		return flag && coolDownUntil > DateTime.UtcNow;
	}
}
