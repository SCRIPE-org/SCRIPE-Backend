using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Core.Application.Abstractions;
using Academy.Application.Contracts;
using SportsCoreContract = SportsCore.Application.Contracts.ISportsCoreContract;
using SportsCoreDtos = SportsCore.Application.DTOs;

namespace Academy.Infrastructure.Adapters;

/// <summary>
/// Infrastructure adapter connecting the Academy module to sovereign SportsCore contracts.
/// Resolves FINDING-ARCH-01 by acting as an anti-corruption layer (ACL) / adapter
/// between Academy.Application.Contracts.IAcademySportsContract and SportsCore.Application.
/// </summary>
public sealed class AcademySportsAdapter : IAcademySportsContract
{
    private readonly SportsCoreContract _sportsCoreContract;
    private readonly ICurrentUser? _currentUser;

    public AcademySportsAdapter(SportsCoreContract sportsCoreContract, ICurrentUser? currentUser = null)
    {
        _sportsCoreContract = sportsCoreContract ?? throw new ArgumentNullException(nameof(sportsCoreContract));
        _currentUser = currentUser;
    }

    public async Task<IReadOnlyList<SportDto>> GetActiveSportsAsync(CancellationToken ct = default)
    {
        var sports = await _sportsCoreContract.GetActiveSportsAsync(ct);
        return sports.Select(MapSport).ToList();
    }

    public async Task<IReadOnlyList<DisciplineDto>> GetDisciplinesBySportAsync(Guid sportId, CancellationToken ct = default)
    {
        var disciplines = await _sportsCoreContract.GetDisciplinesBySportAsync(sportId, ct);
        return disciplines.Select(MapDiscipline).ToList();
    }

    public async Task<SportDto?> GetSportByIdAsync(Guid sportId, CancellationToken ct = default)
    {
        var sport = await _sportsCoreContract.GetSportByIdAsync(sportId, ct);
        return sport == null ? null : MapSport(sport);
    }

    public async Task<DisciplineDto?> GetDisciplineByIdAsync(Guid disciplineId, CancellationToken ct = default)
    {
        var discipline = await _sportsCoreContract.GetDisciplineByIdAsync(disciplineId, ct);
        return discipline == null ? null : MapDiscipline(discipline);
    }

    public Task<bool> IsSportValidAsync(Guid sportId, CancellationToken ct = default)
    {
        return _sportsCoreContract.IsSportValidAsync(sportId, ct);
    }

    public Task<bool> IsDisciplineValidAsync(Guid sportId, Guid disciplineId, CancellationToken ct = default)
    {
        return _sportsCoreContract.IsDisciplineValidAsync(sportId, disciplineId, ct);
    }

    public async Task<AthleteProfileDto> GetOrCreateAthleteProfileAsync(Guid tenantId, Guid partyId, CancellationToken ct = default)
    {
        var profile = await _sportsCoreContract.GetOrCreateAthleteProfileAsync(tenantId, partyId, ct);
        return MapAthleteProfile(profile);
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
        var participation = await _sportsCoreContract.AddSportParticipationAsync(
            tenantId,
            athleteProfileId,
            sportId,
            disciplineId,
            skillLevel,
            joinedDate,
            ct);

        return MapParticipation(participation);
    }

    public async Task<IReadOnlyList<AthleteSportParticipationDto>> GetAthleteParticipationsAsync(
        Guid athleteProfileId,
        Guid? tenantId,
        CancellationToken ct = default)
    {
        var effectiveTenantId = tenantId ?? _currentUser?.TenantId;
        var participations = await _sportsCoreContract.GetAthleteParticipationsAsync(athleteProfileId, effectiveTenantId, ct);
        return participations.Select(MapParticipation).ToList();
    }

    public Task<IReadOnlyList<AthleteSportParticipationDto>> GetAthleteParticipationsAsync(
        Guid athleteProfileId,
        CancellationToken ct = default)
    {
        return GetAthleteParticipationsAsync(athleteProfileId, _currentUser?.TenantId, ct);
    }

    public Task<bool> EndSportParticipationAsync(
        Guid tenantId,
        Guid athleteProfileId,
        Guid sportId,
        CancellationToken ct = default)
    {
        return _sportsCoreContract.EndSportParticipationAsync(tenantId, athleteProfileId, sportId, ct);
    }

    public async Task<IReadOnlyList<CoachSportProfileDto>> GetCoachProfilesAsync(
        Guid staffMemberId,
        Guid? tenantId,
        CancellationToken ct = default)
    {
        var effectiveTenantId = tenantId ?? _currentUser?.TenantId;
        var coaches = await _sportsCoreContract.GetCoachProfilesAsync(staffMemberId, effectiveTenantId, ct);
        return coaches.Select(MapCoachProfile).ToList();
    }

    public Task<IReadOnlyList<CoachSportProfileDto>> GetCoachProfilesAsync(
        Guid staffMemberId,
        CancellationToken ct = default)
    {
        return GetCoachProfilesAsync(staffMemberId, _currentUser?.TenantId, ct);
    }

    public async Task<IReadOnlyList<CoachSportProfileDto>> GetActiveCoachesBySportAsync(
        Guid tenantId,
        Guid? sportId = null,
        CancellationToken ct = default)
    {
        var coaches = await _sportsCoreContract.GetActiveCoachesBySportAsync(tenantId, sportId, ct);
        return coaches.Select(MapCoachProfile).ToList();
    }

    public Task<bool> IsCoachQualifiedForSportAsync(
        Guid tenantId,
        Guid staffMemberId,
        Guid sportId,
        Guid? disciplineId = null,
        CancellationToken ct = default)
    {
        return _sportsCoreContract.IsCoachQualifiedForSportAsync(tenantId, staffMemberId, sportId, disciplineId, ct);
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
        var coach = await _sportsCoreContract.RegisterCoachProfileAsync(
            tenantId,
            staffMemberId,
            sportId,
            disciplineId,
            qualificationLevel,
            licenseNumber,
            licenseExpiryDate,
            ct);

        return MapCoachProfile(coach);
    }

    #region Mapping Helpers

    private static SportDto MapSport(SportsCoreDtos.SportDto s) =>
        new(s.Id, s.Code, s.NameEn, s.NameAr, s.DescriptionEn, s.DescriptionAr, s.IsActive);

    private static DisciplineDto MapDiscipline(SportsCoreDtos.DisciplineDto d) =>
        new(d.Id, d.SportId, d.Code, d.NameEn, d.NameAr, d.DescriptionEn, d.DescriptionAr, d.IsActive);

    private static AthleteSportParticipationDto MapParticipation(SportsCoreDtos.AthleteSportParticipationDto p) =>
        new(p.Id, p.AthleteProfileId, p.SportId, p.SportNameEn, p.SportNameAr, p.DisciplineId, p.DisciplineNameEn, p.DisciplineNameAr, p.SkillLevel, p.JoinedDate, p.IsActive);

    private static AthleteProfileDto MapAthleteProfile(SportsCoreDtos.AthleteProfileDto a) =>
        new(a.Id, a.PartyId, a.TenantId, a.IsActive, a.Participations.Select(MapParticipation).ToList());

    private static CoachSportProfileDto MapCoachProfile(SportsCoreDtos.CoachSportProfileDto c) =>
        new(c.Id, c.StaffMemberId, c.TenantId, c.SportId, c.SportNameEn, c.SportNameAr, c.DisciplineId, c.DisciplineNameEn, c.DisciplineNameAr, c.QualificationLevel, c.LicenseNumber, c.LicenseExpiryDate, c.IsActive);

    #endregion
}
