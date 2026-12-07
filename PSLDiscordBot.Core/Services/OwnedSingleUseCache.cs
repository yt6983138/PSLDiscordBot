using BitFaster.Caching;
using BitFaster.Caching.Lru;

namespace PSLDiscordBot.Core.Services;

/// <summary>
/// Process-local pending workflow entries, each owned by one Discord user. Payloads hold submitted values or selection
/// references only; they must not retain saves, requesters, or tokens. <see cref="TryTake"/> removes the entry atomically
/// and only for its owner.
/// </summary>
public sealed class OwnedSingleUseCache<TPayload> where TPayload : class
{
	private readonly record struct Entry(ulong OwnerUserId, TPayload Payload);

	public static readonly TimeSpan LifeTime = TimeSpan.FromMinutes(15);

	private readonly ICache<Guid, Entry> _cache = new ConcurrentLruBuilder<Guid, Entry>()
		.WithExpireAfterWrite(LifeTime)
		.WithCapacity(1024)
		.Build();

	/// <summary>
	/// Stores a payload for <paramref name="ownerUserId"/> and returns its identifier.
	/// </summary>
	public Guid Add(ulong ownerUserId, TPayload payload)
	{
		Guid id = Guid.NewGuid();
		this._cache.AddOrUpdate(id, new(ownerUserId, payload));
		return id;
	}

	/// <summary>
	/// Removes and returns the payload when it exists, has not expired, and belongs to <paramref name="ownerUserId"/>.
	/// Returns null otherwise, leaving another user's entry untouched.
	/// </summary>
	public TPayload? TryTake(ulong ownerUserId, Guid id)
	{
		if (!this._cache.TryGet(id, out Entry entry) || entry.OwnerUserId != ownerUserId)
			return null;

		if (this._cache.TryRemove(new KeyValuePair<Guid, Entry>(id, entry)))
			return entry.Payload;

		return null;
	}
}
