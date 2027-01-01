namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Deterministic connection resolver enforcing priority rules, ambiguity quarantine,
/// and historical operation pinning without silent fallbacks.
/// </summary>
public interface IDeterministicConnectionResolver
{
    /// <summary>Resolves a connection binding deterministically according to <paramref name="request"/>.</summary>
    Task<ConnectionResolutionResult> ResolveAsync(
        ConnectionResolutionRequest request,
        CancellationToken ct = default
    );
}
