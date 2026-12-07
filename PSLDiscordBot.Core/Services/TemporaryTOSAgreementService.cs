using BitFaster.Caching;
using BitFaster.Caching.Lru;

namespace PSLDiscordBot.Core.Services;

public class TemporaryTOSAgreementService
{
	private readonly ICache<ulong, bool> _cache = new ConcurrentLruBuilder<ulong, bool>()
		.WithExpireAfterWrite(TimeSpan.FromMinutes(15))
		.WithCapacity(1024)
		.Build();

	public void Set(ulong userId, bool agreed)
	{
		this._cache.AddOrUpdate(userId, agreed);
	}
	public bool HasAgreed(ulong userId)
	{
		return this._cache.TryGet(userId, out bool agreed) && agreed;
	}
}
