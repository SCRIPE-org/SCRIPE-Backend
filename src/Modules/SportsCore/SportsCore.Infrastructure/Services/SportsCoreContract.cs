using Core.Application.Abstractions;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using SportsCore.Application.Contracts;
using SportsCore.Application.DTOs;
using SportsCore.Domain.Entities;
using SportsCore.Infrastructure.Persistence;

namespace SportsCore.Infrastructure.Services;

public sealed class SportsCoreContract : ISportsCoreContract
{
    private readonly SportsCoreDbContext _context;
    private readonly ICurrentUser? _currentUser;

    public SportsCoreContract(SportsCoreDbContext context, ICurrentUser? currentUser = null)
    {
        _context = context;
        _currentUser = currentUser;
    }

    private void RequireTenantContext(Guid tenantId)
    {
        // The caller-provided tenant ID is never authority for tenant data. The
        // effective tenant includes an authorized platform-admin drill-down.
        if (tenantId != Guid.Empty && _currentUser?.IsAuthenticated == true && _currentUser.TenantId == tenantId)
            return;

        // Explicit provisioning runs without an HTTP principal. No other missing
        // tenant context may access tenant-owned sporting records.
        if (tenantId != Guid.Empty && SeedingScope.IsActive)
            return;

        throw new UnauthorizedAccessException("SportsCore tenant context is not authorized.");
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
        RequireTenantContext(tenantId);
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
        RequireTenantContext(tenantId);
        // Strict tenant isolation: verify athlete profile belongs to this tenant
        var profile = await _context.AthleteProfiles.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == athleteProfileId && p.TenantId == tenantId, ct);
        if (profile == null)
        {
            throw new InvalidOperationException($"Athlete profile '{athleteProfileId}' was not found for tenant '{tenantId}'.");
        }

        // Idempotent upsert on (tenantId, athleteProfileId, sportId) (DEF-002)
        var existing = await _context.AthleteSportParticipations
            .FirstOrDefaultAsync(p => p.TenantId == tenantId && p.AthleteProfileId == athleteProfileId && p.SportId == sportId && !p.IsDeleted, ct);

        AthleteSportParticipation participation;
        if (existing != null)
        {
            participation = existing;
            if (!existing.IsActive)
            {
                existing.IsActive = true;
                existing.JoinedDate = joinedDate;
            }
            if (!string.IsNullOrWhiteSpace(skillLevel))
            {
                existing.SkillLevel = skillLevel;
            }
            if (disciplineId.HasValue)
            {
                existing.DisciplineId = disciplineId.Value;
            }
            _context.AthleteSportParticipations.Update(existing);
            await _context.SaveChangesAsync(ct);
        }
        else
        {
            participation = new AthleteSportParticipation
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
        }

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

    public async Task<IReadOnlyList<AthleteSportParticipationDto>> GetAthleteParticipationsAsync(Guid athleteProfileId, Guid? tenantId, CancellationToken ct = default)
    {
        var authorizedTenantId = tenantId ?? _currentUser?.TenantId ?? Guid.Empty;
        RequireTenantContext(authorizedTenantId);

        // Ensure the athlete profile belongs to the authorized effective tenant.
        var profileExists = await _context.AthleteProfiles.AsNoTracking()
            .AnyAsync(p => p.Id == athleteProfileId && p.TenantId == authorizedTenantId, ct);
        if (!profileExists)
        {
            // Strict isolation: do not return records for an athlete belonging to a different tenant.
            return Array.Empty<AthleteSportParticipationDto>();
        }

        var query = _context.AthleteSportParticipations
            .AsNoTracking()
            .Include(p => p.Sport)
            .Include(p => p.Discipline)
            .Where(p => p.AthleteProfileId == athleteProfileId && p.IsActive);

        query = query.Where(p => p.TenantId == authorizedTenantId);

        var list = await query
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

        // Read-time deduplication by SportId (highest level) (DEF-002)
        return list
            .GroupBy(p => p.SportId)
            .Select(g => g.First())
            .ToList();
    }

    public Task<IReadOnlyList<AthleteSportParticipationDto>> GetAthleteParticipationsAsync(Guid athleteProfileId, CancellationToken ct = default)
        => GetAthleteParticipationsAsync(athleteProfileId, _currentUser?.TenantId, ct);

    public async Task<bool> EndSportParticipationAsync(
        Guid tenantId,
        Guid athleteProfileId,
        Guid sportId,
        CancellationToken ct = default)
    {
        RequireTenantContext(tenantId);
        var participations = await _context.AthleteSportParticipations
            .Where(p => p.TenantId == tenantId && p.AthleteProfileId == athleteProfileId && p.SportId == sportId && !p.IsDeleted && p.IsActive)
            .ToListAsync(ct);

        if (!participations.Any())
        {
            return false;
        }

        foreach (var p in participations)
        {
            p.IsActive = false;
            _context.AthleteSportParticipations.Update(p);
        }

        await _context.SaveChangesAsync(ct);
        return true;
    }

    public async Task<IReadOnlyList<CoachSportProfileDto>> GetCoachProfilesAsync(Guid staffMemberId, Guid? tenantId, CancellationToken ct = default)
    {
        var authorizedTenantId = tenantId ?? _currentUser?.TenantId ?? Guid.Empty;
        RequireTenantContext(authorizedTenantId);

        var query = _context.CoachSportProfiles
            .AsNoTracking()
            .Include(c => c.Sport)
            .Include(c => c.Discipline)
            .Where(c => c.StaffMemberId == staffMemberId && c.IsActive);

        query = query.Where(c => c.TenantId == authorizedTenantId);

        return await query.Select(c => new CoachSportProfileDto(
            c.Id,
            c.StaffMemberId,
            c.TenantId,
            c.SportId,
            c.Sport != null ? c.Sport.NameEn : "Sport",
            c.Sport != null ? c.Sport.NameAr : "رياضة",
            c.DisciplineId,
            c.Discipline != null ? c.Discipline.NameEn : null,
            c.Discipline != null ? c.Discipline.NameAr : null,
            c.QualificationLevel,
            c.LicenseNumber,
            c.LicenseExpiryDate,
            c.IsActive
        )).ToListAsync(ct);
    }

    public Task<IReadOnlyList<CoachSportProfileDto>> GetCoachProfilesAsync(Guid staffMemberId, CancellationToken ct = default)
        => GetCoachProfilesAsync(staffMemberId, _currentUser?.TenantId, ct);

    public async Task<IReadOnlyList<CoachSportProfileDto>> GetActiveCoachesBySportAsync(Guid tenantId, Guid? sportId = null, CancellationToken ct = default)
    {
        RequireTenantContext(tenantId);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var query = _context.CoachSportProfiles
            .AsNoTracking()
            .Include(c => c.Sport)
            .Include(c => c.Discipline)
            .Where(c => c.TenantId == tenantId && c.IsActive && (c.LicenseExpiryDate == null || c.LicenseExpiryDate >= today));

        if (sportId.HasValue)
        {
            query = query.Where(c => c.SportId == sportId.Value);
        }

        return await query.Select(c => new CoachSportProfileDto(
            c.Id,
            c.StaffMemberId,
            c.TenantId,
            c.SportId,
            c.Sport != null ? c.Sport.NameEn : "Sport",
            c.Sport != null ? c.Sport.NameAr : "رياضة",
            c.DisciplineId,
            c.Discipline != null ? c.Discipline.NameEn : null,
            c.Discipline != null ? c.Discipline.NameAr : null,
            c.QualificationLevel,
            c.LicenseNumber,
            c.LicenseExpiryDate,
            c.IsActive
        )).ToListAsync(ct);
    }

    public async Task<bool> IsCoachQualifiedForSportAsync(Guid tenantId, Guid staffMemberId, Guid sportId, Guid? disciplineId = null, CancellationToken ct = default)
    {
        RequireTenantContext(tenantId);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var query = _context.CoachSportProfiles
            .AsNoTracking()
            .Where(c => c.TenantId == tenantId
                     && c.StaffMemberId == staffMemberId
                     && c.SportId == sportId
                     && c.IsActive
                     && (c.LicenseExpiryDate == null || c.LicenseExpiryDate >= today));

        if (disciplineId.HasValue)
        {
            query = query.Where(c => c.DisciplineId == null || c.DisciplineId == disciplineId.Value);
        }

        return await query.AnyAsync(ct);
    }

    public async Task<CoachSportProfileDto> RegisterCoachProfileAsync(
        Guid tenantId,
        Guid staffMemberId,
        Guid sportId,
        Guid? disciplineId,
        string? qualificationLevel,
        string? licenseNumber,
        DateOnly? licenseExpiryDate,
        CancellationToken ct = default)
    {
        RequireTenantContext(tenantId);
        var coachProfile = new CoachSportProfile
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            StaffMemberId = staffMemberId,
            SportId = sportId,
            DisciplineId = disciplineId,
            QualificationLevel = qualificationLevel,
            LicenseNumber = licenseNumber,
            LicenseExpiryDate = licenseExpiryDate,
            IsActive = true
        };

        await _context.CoachSportProfiles.AddAsync(coachProfile, ct);
        await _context.SaveChangesAsync(ct);

        var sport = await _context.Sports.AsNoTracking().FirstOrDefaultAsync(s => s.Id == sportId, ct);
        var discipline = disciplineId.HasValue
            ? await _context.Disciplines.AsNoTracking().FirstOrDefaultAsync(d => d.Id == disciplineId.Value, ct)
            : null;

        return new CoachSportProfileDto(
            coachProfile.Id,
            coachProfile.StaffMemberId,
            coachProfile.TenantId,
            coachProfile.SportId,
            sport?.NameEn ?? "Sport",
            sport?.NameAr ?? "رياضة",
            coachProfile.DisciplineId,
            discipline?.NameEn,
            discipline?.NameAr,
            coachProfile.QualificationLevel,
            coachProfile.LicenseNumber,
            coachProfile.LicenseExpiryDate,
            coachProfile.IsActive
        );
    }
}
