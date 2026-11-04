namespace Core.Application.Idempotency;

/// <summary>
/// Request-scoped ambient context for idempotency transport metadata and replay state.
/// Populated by <c>IdempotencyMiddleware</c> at the HTTP ingress boundary and consumed by
/// <c>IdempotencyBehavior</c>, application handlers, and <c>IdempotencyResultFilter</c>.
/// </summary>
public interface IIdempotencyContext
{
    /// <summary>
    /// Normalized idempotency key extracted from <c>Idempotency-Key</c> or <c>X-Idempotency-Key</c>
    /// for the current request, or <c>null</c> when none was supplied.
    /// </summary>
    string? IdempotencyKey { get; }

    /// <summary>
    /// Normalized request nonce extracted from <c>X-Request-Nonce</c> for the current request,
    /// or <c>null</c> when none was supplied.
    /// </summary>
    string? RequestNonce { get; }

    /// <summary>
    /// Indicates whether the current command execution resolved as an idempotent replay of a prior operation.
    /// When <c>true</c>, the HTTP pipeline emits <c>Idempotency-Replayed: true</c> and normalizes
    /// <c>201 Created</c> responses to <c>200 OK</c>.
    /// </summary>
    bool IsReplay { get; }

    /// <summary>
    /// Resolves the effective idempotency key by preferring the HTTP header <see cref="IdempotencyKey"/>
    /// first, then <paramref name="explicitKey"/> (fallback/body key if non-whitespace), and optionally
    /// <see cref="RequestNonce"/> when <paramref name="allowNonceFallback"/> is <c>true</c>.
    /// </summary>
    string? ResolveKey(string? explicitKey = null, bool allowNonceFallback = false);

    /// <summary>
    /// Sets the ambient idempotency key for the current request scope.
    /// </summary>
    void SetIdempotencyKey(string? idempotencyKey);

    /// <summary>
    /// Sets the ambient request nonce for the current request scope.
    /// </summary>
    void SetRequestNonce(string? requestNonce);

    /// <summary>
    /// Marks the current request execution as an idempotent replay.
    /// </summary>
    void MarkReplay(bool isReplay = true);
}

/// <summary>
/// Default request-scoped implementation of <see cref="IIdempotencyContext"/>.
/// </summary>
public sealed class IdempotencyContext : IIdempotencyContext
{
    private static readonly AsyncLocal<IIdempotencyContext?> AmbientCurrent = new();

    /// <summary>
    /// Gets the ambient <see cref="IIdempotencyContext"/> for the current async execution flow,
    /// populated by <c>IdempotencyMiddleware</c> during HTTP request processing.
    /// </summary>
    public static IIdempotencyContext? Current => AmbientCurrent.Value;

    /// <summary>
    /// Establishes an ambient <see cref="IIdempotencyContext"/> scope for the current async flow
    /// and restores the previous context on disposal.
    /// </summary>
    public static IDisposable BeginAmbientScope(IIdempotencyContext context)
    {
        var previous = AmbientCurrent.Value;
        AmbientCurrent.Value = context;
        return new AmbientScope(previous);
    }

    /// <summary>
    /// Resolves the effective idempotency key from the ambient <see cref="Current"/> context
    /// (strictly preferring the HTTP <c>Idempotency-Key</c> header over any body fallback),
    /// or trims <paramref name="fallbackKey"/> when no ambient header is active.
    /// </summary>
    public static string? ResolveAmbientKey(string? fallbackKey = null, bool allowNonceFallback = false)
    {
        var current = AmbientCurrent.Value;
        if (current is not null)
        {
            return current.ResolveKey(fallbackKey, allowNonceFallback);
        }

        return string.IsNullOrWhiteSpace(fallbackKey) ? null : fallbackKey.Trim();
    }

    /// <summary>
    /// Resolves the effective idempotency key from the ambient <see cref="Current"/> context,
    /// returning <see cref="string.Empty"/> when none is present.
    /// </summary>
    public static string ResolveAmbientKeyOrEmpty(string? fallbackKey = null, bool allowNonceFallback = false) =>
        ResolveAmbientKey(fallbackKey, allowNonceFallback) ?? string.Empty;

    public string? IdempotencyKey { get; private set; }

    public string? RequestNonce { get; private set; }

    public bool IsReplay { get; private set; }

    public string? ResolveKey(string? explicitKey = null, bool allowNonceFallback = false)
    {
        if (!string.IsNullOrWhiteSpace(IdempotencyKey))
        {
            return IdempotencyKey;
        }

        if (!string.IsNullOrWhiteSpace(explicitKey))
        {
            return explicitKey.Trim();
        }

        if (allowNonceFallback && !string.IsNullOrWhiteSpace(RequestNonce))
        {
            return RequestNonce;
        }

        return null;
    }

    public void SetIdempotencyKey(string? idempotencyKey)
    {
        IdempotencyKey = string.IsNullOrWhiteSpace(idempotencyKey)
            ? null
            : idempotencyKey.Trim();
    }

    public void SetRequestNonce(string? requestNonce)
    {
        RequestNonce = string.IsNullOrWhiteSpace(requestNonce)
            ? null
            : requestNonce.Trim();
    }

    public void MarkReplay(bool isReplay = true)
    {
        IsReplay = isReplay;
    }

    private sealed class AmbientScope(IIdempotencyContext? previous) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            AmbientCurrent.Value = previous;
        }
    }
}
