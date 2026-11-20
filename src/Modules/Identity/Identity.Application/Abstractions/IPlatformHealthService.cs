using Identity.Application.DTOs.PlatformHealth;

namespace Identity.Application.Abstractions;

/// <summary>
/// Service abstraction for sampling runtime CLR vitals, infrastructure latencies,
/// and registered module state for the Platform Command Center.
/// </summary>
public interface IPlatformHealthService
{
    /// <summary>
    /// Samples runtime CLR vitals, infrastructure latencies, and registered module state.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A snapshot of platform health metrics.</returns>
    Task<PlatformHealthResponse> GetHealthAsync(CancellationToken ct = default);
}
