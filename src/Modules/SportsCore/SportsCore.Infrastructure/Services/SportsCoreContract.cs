using Microsoft.EntityFrameworkCore;
using SportsCore.Application.Contracts;
using SportsCore.Application.DTOs;
using SportsCore.Infrastructure.Persistence;

namespace SportsCore.Infrastructure.Services;

public sealed class SportsCoreContract : ISportsCoreContract
{
    private readonly SportsCoreDbContext _context;

    public SportsCoreContract(SportsCoreDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<SportDto>> GetActiveSportsAsync(CancellationToken ct = default)
    {
        return await _context.Sports
            .AsNoTracking()
            .Where(s => s.IsActive)
            .OrderBy(s => s.NameEn)
            .Select(s => new SportDto(
                s.Id,
                s.Code,
                s.NameEn,
                s.NameAr,
                s.DescriptionEn,
                s.DescriptionAr,
                s.IsActive
            ))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<DisciplineDto>> GetDisciplinesBySportAsync(Guid sportId, CancellationToken ct = default)
    {
        return await _context.Disciplines
            .AsNoTracking()
            .Where(d => d.SportId == sportId && d.IsActive)
            .OrderBy(d => d.NameEn)
            .Select(d => new DisciplineDto(
                d.Id,
                d.SportId,
                d.Code,
                d.NameEn,
                d.NameAr,
                d.DescriptionEn,
                d.DescriptionAr,
                d.IsActive
            ))
            .ToListAsync(ct);
    }

    public async Task<SportDto?> GetSportByIdAsync(Guid sportId, CancellationToken ct = default)
    {
        var s = await _context.Sports.AsNoTracking().FirstOrDefaultAsync(s => s.Id == sportId, ct);
        return s == null ? null : new SportDto(s.Id, s.Code, s.NameEn, s.NameAr, s.DescriptionEn, s.DescriptionAr, s.IsActive);
    }

    public async Task<DisciplineDto?> GetDisciplineByIdAsync(Guid disciplineId, CancellationToken ct = default)
    {
        var d = await _context.Disciplines.AsNoTracking().FirstOrDefaultAsync(d => d.Id == disciplineId, ct);
        return d == null ? null : new DisciplineDto(d.Id, d.SportId, d.Code, d.NameEn, d.NameAr, d.DescriptionEn, d.DescriptionAr, d.IsActive);
    }

    public async Task<bool> IsSportValidAsync(Guid sportId, CancellationToken ct = default)
    {
        return await _context.Sports.AsNoTracking().AnyAsync(s => s.Id == sportId && s.IsActive, ct);
    }

    public async Task<bool> IsDisciplineValidAsync(Guid sportId, Guid disciplineId, CancellationToken ct = default)
    {
        return await _context.Disciplines.AsNoTracking().AnyAsync(d => d.Id == disciplineId && d.SportId == sportId && d.IsActive, ct);
    }
}
