namespace Academy.Application.Abstractions;

/// <summary>
/// Sovereign service generating tenant-scoped, monotonic, unique, human-readable Academy Athlete Numbers.
/// Ensures concurrency-safe generation (e.g. ATH-00001, ATH-00002).
/// </summary>
public interface IAthleteNumberGenerator
{
    Task<string> NextAthleteNumberAsync(Guid tenantId, CancellationToken ct = default);
}
