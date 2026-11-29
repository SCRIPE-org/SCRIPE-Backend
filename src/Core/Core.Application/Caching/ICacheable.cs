namespace Core.Application.Caching;

/// <summary>
/// Marker interface for queries that should be cached.
/// Implement on any IRequest to enable automatic caching via CachingBehavior.
/// The pipeline automatically appends authenticated user, tenant, actor, and hierarchy scope
/// to the provided key so tenant-sensitive responses are not shared across callers.
/// </summary>
public interface ICacheable
{
    /// <summary>
    /// Logical cache key for this request before pipeline security scoping is appended.
    /// Keep the domain prefix first so mutation commands can invalidate all scoped variants
    /// with <see cref="IInvalidatesCache.CachePrefixesToInvalidate"/>.
    /// Example: "Roles:all" or "Permissions:categories".
    /// </summary>
    string CacheKey { get; }

    /// <summary>
    /// Cache expiration time. Default is 5 minutes if null.
    /// </summary>
    TimeSpan? Expiration => null;
}

/// <summary>
/// Marker interface for commands that should invalidate cache entries.
/// After the command executes successfully, the specified cache keys/prefixes will be removed.
/// </summary>
public interface IInvalidatesCache
{
    /// <summary>
    /// Exact cache keys to invalidate after this command succeeds.
    /// Example: ["Roles:abc-123"]
    /// Default: empty (no exact key invalidation).
    /// </summary>
    string[] CacheKeysToInvalidate => [];

    /// <summary>
    /// Cache prefixes to invalidate (removes ALL keys starting with this prefix).
    /// Example: ["Roles:", "AuthorizedNavigation:"] → removes Roles:all, Roles:abc, AuthorizedNavigation:user1, etc.
    /// This is the recommended approach for most cache invalidation.
    /// </summary>
    string[] CachePrefixesToInvalidate { get; }
}

/// <summary>
/// Optional post-cache hook executed by <see cref="Behaviors.CachingBehavior{TRequest,TResponse}"/>
/// so unkeyed request arguments (such as Tier 1 deep-link <c>?redirect=</c>) can be evaluated
/// post-cache without multiplying cache keys or polluting the shared cache entry.
/// </summary>
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TResponse">The response type.</typeparam>
public interface ICachePostProcessor<TRequest, TResponse>
{
    /// <summary>
    /// When <paramref name="request"/> carries unkeyed arguments, produces <paramref name="baseRequest"/>
    /// with those arguments stripped so the shared cache always stores a clean base response.
    /// </summary>
    bool TryNormalizeForCache(TRequest request, out TRequest baseRequest);

    /// <summary>
    /// Applies unkeyed per-request post-cache transformations to <paramref name="baseResponse"/>.
    /// </summary>
    TResponse ApplyPostCache(TRequest request, TResponse baseResponse);
}
