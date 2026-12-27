using Core.Application.Abstractions;
using Core.Application.Abstractions.Sports;
using Core.Application.Common;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using SportsCore.Domain.Entities;
using SportsCore.Infrastructure.Persistence;

namespace SportsCore.Infrastructure.Services;

/// <summary>
/// Sovereign implementation of <see cref="ISportsCoreContract"/> backed by <see cref="SportsCoreDbContext"/>.
/// Enforces tenant isolation, soft-delete (<c>!IsDeleted</c>) filtering, duplicate checks,
/// and non-throwing <see cref="Result{T}"/> error semantics.
/// </summary>
public sealed class SportsCoreContract : ISportsCoreContract
{
    private readonly SportsCoreDbContext _context;
    private readonly ICurrentUser? _currentUser;

    public SportsCoreContract(SportsCoreDbContext context, ICurrentUser? currentUser = null)
    {
        _context = context;
        _currentUser = currentUser;
    }

    private bool TryAuthorizeTenantContext(Guid tenantId, out Error error)
    {
        // The caller-provided tenant ID is never authority for tenant data. The
        // effective tenant includes an authorized platform-user drill-down.
        if (
            tenantId != Guid.Empty
            && _currentUser?.IsAuthenticated == true
            && _currentUser.TenantId == tenantId
        )
        {
            error = Error.None;
            return true;
        }

        // Explicit provisioning runs without an HTTP principal. No other missing
        // tenant context may access tenant-owned sporting records.
        if (tenantId != Guid.Empty && SeedingScope.IsActive)
        {
            error = Error.None;
            return true;
        }

        error = Error.Unauthorized(
            "SportsCore.UnauthorizedTenant",
            "SportsCore tenant context is not authorized."
        );
        return false;
    }

    public async Task<Result<IReadOnlyList<SportDto>>> GetActiveSportsAsync(
        CancellationToken ct = default
    )
    {
        IReadOnlyList<SportDto> sports = await _context
            .Sports.AsNoTracking()
            .Where(s => !s.IsDeleted && s.IsActive)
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

        return Result<IReadOnlyList<SportDto>>.Success(sports);
    }

    public async Task<Result<IReadOnlyList<DisciplineDto>>> GetDisciplinesBySportAsync(
        Guid sportId,
        CancellationToken ct = default
    )
    {
        IReadOnlyList<DisciplineDto> disciplines = await _context
            .Disciplines.AsNoTracking()
            .Where(d => d.SportId == sportId && !d.IsDeleted && d.IsActive)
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

        return Result<IReadOnlyList<DisciplineDto>>.Success(disciplines);
    }

    public async Task<Result<SportDto?>> GetSportByIdAsync(
        Guid sportId,
        CancellationToken ct = default
    )
    {
        var sport = await _context
            .Sports.AsNoTracking()
            .Where(s => s.Id == sportId && !s.IsDeleted)
            .Select(s => new SportDto(
                s.Id,
                s.Code,
                s.NameEn,
                s.NameAr,
                s.DescriptionEn,
                s.DescriptionAr,
                s.IsActive
            ))
            .FirstOrDefaultAsync(ct);

        return Result<SportDto?>.Success(sport);
    }

    public async Task<Result<DisciplineDto?>> GetDisciplineByIdAsync(
        Guid disciplineId,
        CancellationToken ct = default
    )
    {
        var discipline = await _context
            .Disciplines.AsNoTracking()
            .Where(d => d.Id == disciplineId && !d.IsDeleted)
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
            .FirstOrDefaultAsync(ct);

        return Result<DisciplineDto?>.Success(discipline);
    }

    public async Task<Result<bool>> IsSportValidAsync(Guid sportId, CancellationToken ct = default)
    {
        var valid = await _context
            .Sports.AsNoTracking()
            .AnyAsync(s => s.Id == sportId && !s.IsDeleted && s.IsActive, ct);

        return Result<bool>.Success(valid);
    }

    public async Task<Result<bool>> IsDisciplineValidAsync(
        Guid sportId,
        Guid disciplineId,
        CancellationToken ct = default
    )
    {
        var valid = await _context
            .Disciplines.AsNoTracking()
            .AnyAsync(
                d => d.Id == disciplineId && d.SportId == sportId && !d.IsDeleted && d.IsActive,
                ct
            );

        return Result<bool>.Success(valid);
    }

    public async Task<Result<AthleteProfileDto>> GetOrCreateAthleteProfileAsync(
        Guid tenantId,
        Guid contactId,
        CancellationToken ct = default
    )
    {
        if (!TryAuthorizeTenantContext(tenantId, out var error))
        {
            return Result.Failure<AthleteProfileDto>(error);
        }

        if (contactId == Guid.Empty)
        {
            return Result.Failure<AthleteProfileDto>(
                Error.Validation("SportsCore.ContactId.Required", "ContactId is required.")
            );
        }

        var profile = await _context
            .AthleteProfiles.Include(p =>
                p.Participations.Where(part => !part.IsDeleted && part.IsActive)
            )
                .ThenInclude(part => part.Sport)
            .Include(p => p.Participations.Where(part => !part.IsDeleted && part.IsActive))
                .ThenInclude(part => part.Discipline)
            .FirstOrDefaultAsync(
                p => p.TenantId == tenantId && p.ContactId == contactId && !p.IsDeleted,
                ct
            );

        if (profile == null)
        {
            profile = new AthleteProfile
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                ContactId = contactId,
                IsActive = true,
            };

            await _context.AthleteProfiles.AddAsync(profile, ct);
            await _context.SaveChangesAsync(ct);
        }

        var participationDtos = profile
            .Participations.Where(part =>
                !part.IsDeleted && (part.Sport == null || !part.Sport.IsDeleted)
            )
            .Select(part => new AthleteSportParticipationDto(
                part.Id,
                part.AthleteProfileId,
                part.SportId,
                part.Sport?.NameEn ?? "Unknown Sport",
                part.Sport?.NameAr ?? "رياضة غير معروفة",
                part.DisciplineId,
                part.Discipline != null && !part.Discipline.IsDeleted
                    ? part.Discipline.NameEn
                    : null,
                part.Discipline != null && !part.Discipline.IsDeleted
                    ? part.Discipline.NameAr
                    : null,
                part.SkillLevel,
                part.JoinedDate,
                part.IsActive
            ))
            .ToList();

        return Result<AthleteProfileDto>.Success(
            new AthleteProfileDto(
                profile.Id,
                profile.ContactId,
                profile.TenantId,
                profile.IsActive,
                participationDtos
            )
        );
    }

    public async Task<Result<AthleteSportParticipationDto>> AddSportParticipationAsync(
        Guid tenantId,
        Guid athleteProfileId,
        Guid sportId,
        Guid? disciplineId,
        string skillLevel,
        DateOnly joinedDate,
        CancellationToken ct = default
    )
    {
        if (!TryAuthorizeTenantContext(tenantId, out var error))
        {
            return Result.Failure<AthleteSportParticipationDto>(error);
        }

        // Strict tenant isolation: verify athlete profile belongs to this tenant and is active/non-deleted
        var profileExists = await _context
            .AthleteProfiles.AsNoTracking()
            .AnyAsync(
                p =>
                    p.Id == athleteProfileId
                    && p.TenantId == tenantId
                    && !p.IsDeleted
                    && p.IsActive,
                ct
            );

        if (!profileExists)
        {
            return Result.Failure<AthleteSportParticipationDto>(
                Error.NotFound(
                    "SportsCore.AthleteProfile.NotFound",
                    $"Athlete profile '{athleteProfileId}' was not found for tenant '{tenantId}'."
                )
            );
        }

        var sport = await _context
            .Sports.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == sportId && !s.IsDeleted && s.IsActive, ct);

        if (sport == null)
        {
            return Result.Failure<AthleteSportParticipationDto>(
                Error.NotFound(
                    "SportsCore.Sport.NotFound",
                    $"Active sport '{sportId}' was not found."
                )
            );
        }

        Discipline? discipline = null;
        if (disciplineId.HasValue)
        {
            discipline = await _context
                .Disciplines.AsNoTracking()
                .FirstOrDefaultAsync(
                    d =>
                        d.Id == disciplineId.Value
                        && d.SportId == sportId
                        && !d.IsDeleted
                        && d.IsActive,
                    ct
                );

            if (discipline == null)
            {
                return Result.Failure<AthleteSportParticipationDto>(
                    Error.NotFound(
                        "SportsCore.Discipline.NotFound",
                        $"Active discipline '{disciplineId}' was not found for sport '{sportId}'."
                    )
                );
            }
        }

        // Idempotent upsert on (tenantId, athleteProfileId, sportId)
        var existing = await _context.AthleteSportParticipations.FirstOrDefaultAsync(
            p =>
                p.TenantId == tenantId
                && p.AthleteProfileId == athleteProfileId
                && p.SportId == sportId
                && !p.IsDeleted,
            ct
        );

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
                SkillLevel = string.IsNullOrWhiteSpace(skillLevel) ? "Beginner" : skillLevel,
                JoinedDate = joinedDate,
                IsActive = true,
            };

            await _context.AthleteSportParticipations.AddAsync(participation, ct);
            await _context.SaveChangesAsync(ct);
        }

        return Result<AthleteSportParticipationDto>.Success(
            new AthleteSportParticipationDto(
                participation.Id,
                participation.AthleteProfileId,
                participation.SportId,
                sport.NameEn,
                sport.NameAr,
                participation.DisciplineId,
                discipline?.NameEn,
                discipline?.NameAr,
                participation.SkillLevel,
                participation.JoinedDate,
                participation.IsActive
            )
        );
    }

    public async Task<
        Result<IReadOnlyList<AthleteSportParticipationDto>>
    > GetAthleteParticipationsAsync(
        Guid athleteProfileId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        var authorizedTenantId = tenantId ?? _currentUser?.TenantId ?? Guid.Empty;
        if (!TryAuthorizeTenantContext(authorizedTenantId, out var error))
        {
            return Result.Failure<IReadOnlyList<AthleteSportParticipationDto>>(error);
        }

        // Ensure the athlete profile belongs to the authorized effective tenant.
        var profileExists = await _context
            .AthleteProfiles.AsNoTracking()
            .AnyAsync(
                p => p.Id == athleteProfileId && p.TenantId == authorizedTenantId && !p.IsDeleted,
                ct
            );

        if (!profileExists)
        {
            // Strict isolation: do not return records for an athlete belonging to a different tenant.
            IReadOnlyList<AthleteSportParticipationDto> empty =
                Array.Empty<AthleteSportParticipationDto>();
            return Result<IReadOnlyList<AthleteSportParticipationDto>>.Success(empty);
        }

        var list = await _context
            .AthleteSportParticipations.AsNoTracking()
            .Include(p => p.Sport)
            .Include(p => p.Discipline)
            .Where(p =>
                p.AthleteProfileId == athleteProfileId
                && p.TenantId == authorizedTenantId
                && !p.IsDeleted
                && p.IsActive
                && (p.Sport == null || !p.Sport.IsDeleted)
            )
            .OrderByDescending(p => p.JoinedDate)
            .Select(part => new AthleteSportParticipationDto(
                part.Id,
                part.AthleteProfileId,
                part.SportId,
                part.Sport != null ? part.Sport.NameEn : "Sport",
                part.Sport != null ? part.Sport.NameAr : "رياضة",
                part.DisciplineId,
                part.Discipline != null && !part.Discipline.IsDeleted
                    ? part.Discipline.NameEn
                    : null,
                part.Discipline != null && !part.Discipline.IsDeleted
                    ? part.Discipline.NameAr
                    : null,
                part.SkillLevel,
                part.JoinedDate,
                part.IsActive
            ))
            .ToListAsync(ct);

        // Read-time deduplication by SportId
        IReadOnlyList<AthleteSportParticipationDto> deduplicated = list.GroupBy(p => p.SportId)
            .Select(g => g.First())
            .ToList();

        return Result<IReadOnlyList<AthleteSportParticipationDto>>.Success(deduplicated);
    }

    public Task<Result<IReadOnlyList<AthleteSportParticipationDto>>> GetAthleteParticipationsAsync(
        Guid athleteProfileId,
        CancellationToken ct = default
    ) => GetAthleteParticipationsAsync(athleteProfileId, _currentUser?.TenantId, ct);

    public async Task<Result<bool>> EndSportParticipationAsync(
        Guid tenantId,
        Guid athleteProfileId,
        Guid sportId,
        CancellationToken ct = default
    )
    {
        if (!TryAuthorizeTenantContext(tenantId, out var error))
        {
            return Result.Failure<bool>(error);
        }

        var participations = await _context
            .AthleteSportParticipations.Where(p =>
                p.TenantId == tenantId
                && p.AthleteProfileId == athleteProfileId
                && p.SportId == sportId
                && !p.IsDeleted
                && p.IsActive
            )
            .ToListAsync(ct);

        if (participations.Count == 0)
        {
            return Result<bool>.Success(false);
        }

        foreach (var p in participations)
        {
            p.IsActive = false;
            _context.AthleteSportParticipations.Update(p);
        }

        await _context.SaveChangesAsync(ct);
        return Result<bool>.Success(true);
    }

    public async Task<Result<IReadOnlyList<PublicAthleteSportDto>>> GetPublicAthleteSportsAsync(
        Guid tenantId,
        Guid athleteProfileId,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || athleteProfileId == Guid.Empty)
        {
            return Result.Failure<IReadOnlyList<PublicAthleteSportDto>>(
                Error.Validation(
                    "SportsCore.PublicAthleteSports.InvalidArguments",
                    "Valid tenantId and athleteProfileId are required."
                )
            );
        }

        // Anonymous-safe non-PII projection: callers MUST have already verified the
        // active athlete, active tenant, and Academy.Enabled via cardToken.
        var activeProfileExists = await _context
            .AthleteProfiles.AsNoTracking()
            .AnyAsync(
                p =>
                    p.Id == athleteProfileId
                    && p.TenantId == tenantId
                    && !p.IsDeleted
                    && p.IsActive,
                ct
            );

        if (!activeProfileExists)
        {
            IReadOnlyList<PublicAthleteSportDto> empty = Array.Empty<PublicAthleteSportDto>();
            return Result<IReadOnlyList<PublicAthleteSportDto>>.Success(empty);
        }

        var sports = await _context
            .AthleteSportParticipations.AsNoTracking()
            .Where(p =>
                p.TenantId == tenantId
                && p.AthleteProfileId == athleteProfileId
                && !p.IsDeleted
                && p.IsActive
                && p.Sport != null
                && !p.Sport.IsDeleted
                && p.Sport.IsActive
            )
            .OrderByDescending(p => p.JoinedDate)
            .Select(p => new PublicAthleteSportDto(
                p.Sport!.NameEn,
                p.Sport.NameAr,
                p.Discipline != null && !p.Discipline.IsDeleted && p.Discipline.IsActive
                    ? p.Discipline.NameEn
                    : null,
                p.Discipline != null && !p.Discipline.IsDeleted && p.Discipline.IsActive
                    ? p.Discipline.NameAr
                    : null
            ))
            .ToListAsync(ct);

        IReadOnlyList<PublicAthleteSportDto> distinctSports = sports.Distinct().ToList();
        return Result<IReadOnlyList<PublicAthleteSportDto>>.Success(distinctSports);
    }

    public async Task<Result<IReadOnlyList<CoachSportProfileDto>>> GetCoachProfilesAsync(
        Guid staffMemberId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        var authorizedTenantId = tenantId ?? _currentUser?.TenantId ?? Guid.Empty;
        if (!TryAuthorizeTenantContext(authorizedTenantId, out var error))
        {
            return Result.Failure<IReadOnlyList<CoachSportProfileDto>>(error);
        }

        IReadOnlyList<CoachSportProfileDto> list = await _context
            .CoachSportProfiles.AsNoTracking()
            .Include(c => c.Sport)
            .Include(c => c.Discipline)
            .Where(c =>
                c.StaffMemberId == staffMemberId
                && c.TenantId == authorizedTenantId
                && !c.IsDeleted
                && c.IsActive
                && (c.Sport == null || !c.Sport.IsDeleted)
            )
            .Select(c => new CoachSportProfileDto(
                c.Id,
                c.StaffMemberId,
                c.TenantId,
                c.SportId,
                c.Sport != null ? c.Sport.NameEn : "Sport",
                c.Sport != null ? c.Sport.NameAr : "رياضة",
                c.DisciplineId,
                c.Discipline != null && !c.Discipline.IsDeleted ? c.Discipline.NameEn : null,
                c.Discipline != null && !c.Discipline.IsDeleted ? c.Discipline.NameAr : null,
                c.QualificationLevel,
                c.LicenseNumber,
                c.LicenseExpiryDate,
                c.IsActive
            ))
            .ToListAsync(ct);

        return Result<IReadOnlyList<CoachSportProfileDto>>.Success(list);
    }

    public Task<Result<IReadOnlyList<CoachSportProfileDto>>> GetCoachProfilesAsync(
        Guid staffMemberId,
        CancellationToken ct = default
    ) => GetCoachProfilesAsync(staffMemberId, _currentUser?.TenantId, ct);

    public async Task<Result<IReadOnlyList<CoachSportProfileDto>>> GetActiveCoachesBySportAsync(
        Guid tenantId,
        Guid? sportId = null,
        CancellationToken ct = default
    )
    {
        if (!TryAuthorizeTenantContext(tenantId, out var error))
        {
            return Result.Failure<IReadOnlyList<CoachSportProfileDto>>(error);
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var query = _context
            .CoachSportProfiles.AsNoTracking()
            .Include(c => c.Sport)
            .Include(c => c.Discipline)
            .Where(c =>
                c.TenantId == tenantId
                && !c.IsDeleted
                && c.IsActive
                && (c.LicenseExpiryDate == null || c.LicenseExpiryDate >= today)
                && (c.Sport == null || !c.Sport.IsDeleted)
            );

        if (sportId.HasValue)
        {
            query = query.Where(c => c.SportId == sportId.Value);
        }

        IReadOnlyList<CoachSportProfileDto> list = await query
            .Select(c => new CoachSportProfileDto(
                c.Id,
                c.StaffMemberId,
                c.TenantId,
                c.SportId,
                c.Sport != null ? c.Sport.NameEn : "Sport",
                c.Sport != null ? c.Sport.NameAr : "رياضة",
                c.DisciplineId,
                c.Discipline != null && !c.Discipline.IsDeleted ? c.Discipline.NameEn : null,
                c.Discipline != null && !c.Discipline.IsDeleted ? c.Discipline.NameAr : null,
                c.QualificationLevel,
                c.LicenseNumber,
                c.LicenseExpiryDate,
                c.IsActive
            ))
            .ToListAsync(ct);

        return Result<IReadOnlyList<CoachSportProfileDto>>.Success(list);
    }

    public async Task<Result<bool>> IsCoachQualifiedForSportAsync(
        Guid tenantId,
        Guid staffMemberId,
        Guid sportId,
        Guid? disciplineId = null,
        CancellationToken ct = default
    )
    {
        if (!TryAuthorizeTenantContext(tenantId, out var error))
        {
            return Result.Failure<bool>(error);
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var query = _context
            .CoachSportProfiles.AsNoTracking()
            .Where(c =>
                c.TenantId == tenantId
                && c.StaffMemberId == staffMemberId
                && c.SportId == sportId
                && !c.IsDeleted
                && c.IsActive
                && (c.LicenseExpiryDate == null || c.LicenseExpiryDate >= today)
            );

        if (disciplineId.HasValue)
        {
            query = query.Where(c =>
                c.DisciplineId == null || c.DisciplineId == disciplineId.Value
            );
        }

        var qualified = await query.AnyAsync(ct);
        return Result<bool>.Success(qualified);
    }

    public async Task<Result<CoachSportProfileDto>> RegisterCoachProfileAsync(
        Guid tenantId,
        Guid staffMemberId,
        Guid sportId,
        Guid? disciplineId,
        string? qualificationLevel,
        string? licenseNumber,
        DateOnly? licenseExpiryDate,
        CancellationToken ct = default
    )
    {
        if (!TryAuthorizeTenantContext(tenantId, out var error))
        {
            return Result.Failure<CoachSportProfileDto>(error);
        }

        if (staffMemberId == Guid.Empty)
        {
            return Result.Failure<CoachSportProfileDto>(
                Error.Validation("SportsCore.StaffMemberId.Required", "StaffMemberId is required.")
            );
        }

        var sport = await _context
            .Sports.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == sportId && !s.IsDeleted && s.IsActive, ct);

        if (sport == null)
        {
            return Result.Failure<CoachSportProfileDto>(
                Error.NotFound(
                    "SportsCore.Sport.NotFound",
                    $"Active sport '{sportId}' was not found."
                )
            );
        }

        Discipline? discipline = null;
        if (disciplineId.HasValue)
        {
            discipline = await _context
                .Disciplines.AsNoTracking()
                .FirstOrDefaultAsync(
                    d =>
                        d.Id == disciplineId.Value
                        && d.SportId == sportId
                        && !d.IsDeleted
                        && d.IsActive,
                    ct
                );

            if (discipline == null)
            {
                return Result.Failure<CoachSportProfileDto>(
                    Error.NotFound(
                        "SportsCore.Discipline.NotFound",
                        $"Active discipline '{disciplineId}' was not found for sport '{sportId}'."
                    )
                );
            }
        }

        var duplicateExists = await _context
            .CoachSportProfiles.AsNoTracking()
            .AnyAsync(
                c =>
                    c.TenantId == tenantId
                    && c.StaffMemberId == staffMemberId
                    && c.SportId == sportId
                    && c.DisciplineId == disciplineId
                    && !c.IsDeleted
                    && c.IsActive,
                ct
            );

        if (duplicateExists)
        {
            return Result.Failure<CoachSportProfileDto>(
                Error.Conflict(
                    "SportsCore.CoachProfile.Duplicate",
                    "An active coach sport qualification profile already exists for this staff member, sport, and discipline."
                )
            );
        }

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
            IsActive = true,
        };

        await _context.CoachSportProfiles.AddAsync(coachProfile, ct);
        await _context.SaveChangesAsync(ct);

        return Result<CoachSportProfileDto>.Success(
            new CoachSportProfileDto(
                coachProfile.Id,
                coachProfile.StaffMemberId,
                coachProfile.TenantId,
                coachProfile.SportId,
                sport.NameEn,
                sport.NameAr,
                coachProfile.DisciplineId,
                discipline?.NameEn,
                discipline?.NameAr,
                coachProfile.QualificationLevel,
                coachProfile.LicenseNumber,
                coachProfile.LicenseExpiryDate,
                coachProfile.IsActive
            )
        );
    }
}
