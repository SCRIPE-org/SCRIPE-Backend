using SportsCore.Application.DTOs;

namespace SportsCore.Application.Contracts;

/// <summary>
/// Cross-module public contract for querying canonical sports taxonomy.
/// Allows modules like Academy and Venue to resolve sport and discipline identities
/// without direct database access or foreign keys.
/// </summary>
public interface ISportsCoreContract
{
    Task<IReadOnlyList<SportDto>> GetActiveSportsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<DisciplineDto>> GetDisciplinesBySportAsync(Guid sportId, CancellationToken ct = default);
    Task<SportDto?> GetSportByIdAsync(Guid sportId, CancellationToken ct = default);
    Task<DisciplineDto?> GetDisciplineByIdAsync(Guid disciplineId, CancellationToken ct = default);
    Task<bool> IsSportValidAsync(Guid sportId, CancellationToken ct = default);
    Task<bool> IsDisciplineValidAsync(Guid sportId, Guid disciplineId, CancellationToken ct = default);
}
