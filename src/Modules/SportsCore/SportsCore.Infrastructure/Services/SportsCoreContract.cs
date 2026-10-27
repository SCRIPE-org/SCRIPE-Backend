using Microsoft.EntityFrameworkCore;
using SportsCore.Application.Contracts;
using SportsCore.Application.DTOs;
using SportsCore.Domain.Entities;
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

    public async Task<AthleteProfileDto> GetOrCreateAthleteProfileAsync(Guid tenantId, Guid partyId, CancellationToken ct = default)
    {
        var profile = await _context.AthleteProfiles
            .Include(p => p.Participations)
                .ThenInclude(part => part.Sport)
            .Include(p => p.Participations)
                .ThenInclude(part => part.Discipline)
            .FirstOrDefaultAsync(p => p.TenantId == tenantId && p.PartyId == partyId, ct);

        if (profile == null)
        {
            profile = new AthleteProfile
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                PartyId = partyId,
                IsActive = true
            };

            await _context.AthleteProfiles.AddAsync(profile, ct);
            await _context.SaveChangesAsync(ct);
        }

        var participationDtos = profile.Participations.Select(part => new AthleteSportParticipationDto(
            part.Id,
            part.AthleteProfileId,
            part.SportId,
            part.Sport?.NameEn ?? "Unknown Sport",
            part.Sport?.NameAr ?? "رياضة غير معروفة",
            part.DisciplineId,
            part.Discipline?.NameEn,
            part.Discipline?.NameAr,
            part.SkillLevel,
            part.JoinedDate,
            part.IsActive
        )).ToList();

        return new AthleteProfileDto(
            profile.Id,
            profile.PartyId,
            profile.TenantId,
            profile.IsActive,
            participationDtos
        );
    }

    public async Task<AthleteSportParticipationDto> AddSportParticipationAsync(
        Guid tenantId,
        Guid athleteProfileId,
        Guid sportId,
        Guid? disciplineId,
        string skillLevel,
        DateOnly joinedDate,
        CancellationToken ct = default)
    {
        var participation = new AthleteSportParticipation
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            AthleteProfileId = athleteProfileId,
            SportId = sportId,
            DisciplineId = disciplineId,
            SkillLevel = skillLevel,
            JoinedDate = joinedDate,
            IsActive = true
        };

        await _context.AthleteSportParticipations.AddAsync(participation, ct);
        await _context.SaveChangesAsync(ct);

        var sport = await _context.Sports.AsNoTracking().FirstOrDefaultAsync(s => s.Id == sportId, ct);
        var discipline = disciplineId.HasValue
            ? await _context.Disciplines.AsNoTracking().FirstOrDefaultAsync(d => d.Id == disciplineId.Value, ct)
            : null;

        return new AthleteSportParticipationDto(
            participation.Id,
            participation.AthleteProfileId,
            participation.SportId,
            sport?.NameEn ?? "Sport",
            sport?.NameAr ?? "رياضة",
            participation.DisciplineId,
            discipline?.NameEn,
            discipline?.NameAr,
            participation.SkillLevel,
            participation.JoinedDate,
            participation.IsActive
        );
    }

    public async Task<IReadOnlyList<AthleteSportParticipationDto>> GetAthleteParticipationsAsync(Guid athleteProfileId, CancellationToken ct = default)
    {
        return await _context.AthleteSportParticipations
            .AsNoTracking()
            .Include(p => p.Sport)
            .Include(p => p.Discipline)
            .Where(p => p.AthleteProfileId == athleteProfileId && p.IsActive)
            .OrderByDescending(p => p.JoinedDate)
            .Select(part => new AthleteSportParticipationDto(
                part.Id,
                part.AthleteProfileId,
                part.SportId,
                part.Sport != null ? part.Sport.NameEn : "Sport",
                part.Sport != null ? part.Sport.NameAr : "رياضة",
                part.DisciplineId,
                part.Discipline != null ? part.Discipline.NameEn : null,
                part.Discipline != null ? part.Discipline.NameAr : null,
                part.SkillLevel,
                part.JoinedDate,
                part.IsActive
            ))
            .ToListAsync(ct);
    }
}
