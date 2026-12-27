using System.Text.Json;
using System.Text.Json.Nodes;
using Academy.Application.DTOs;
using Academy.Application.Queries;
using Academy.Domain.Enums;
using AstraFlow.Security;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Sports;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;

namespace API.Controllers;

/// <summary>
/// Centralized wire serialization &amp; fail-closed encrypted identifier helpers for Academy HTTP endpoints (SEC-08).
/// Ensures zero raw Guid entity identifiers leak in HTTP route parameters, query filters, JSON request bodies, or JSON responses.
/// </summary>
internal static class AcademyWireMapping
{
    public static bool TryDecryptRequired(
        IIdEncryptionService idEncryption,
        string? token,
        string fieldName,
        out Guid id,
        out Error? error
    )
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            id = Guid.Empty;
            error = Error.Validation(ErrorCodes.InvalidId, $"Encrypted {fieldName} is required.");
            return false;
        }

        var decrypted = idEncryption.TryDecrypt(token.Trim());
        if (!decrypted.HasValue || decrypted.Value == Guid.Empty)
        {
            id = Guid.Empty;
            error = Error.Validation(ErrorCodes.InvalidId, $"Invalid encrypted {fieldName}.");
            return false;
        }

        id = decrypted.Value;
        error = null;
        return true;
    }

    public static bool TryDecryptOptional(
        IIdEncryptionService idEncryption,
        string? token,
        string fieldName,
        out Guid? id,
        out Error? error
    )
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            id = null;
            error = null;
            return true;
        }

        if (!TryDecryptRequired(idEncryption, token, fieldName, out var parsed, out error))
        {
            id = null;
            return false;
        }

        id = parsed;
        return true;
    }

    public static bool TryDecryptList(
        IIdEncryptionService idEncryption,
        IReadOnlyList<string>? tokens,
        string fieldName,
        out IReadOnlyList<Guid>? ids,
        out Error? error
    )
    {
        if (tokens == null)
        {
            ids = null;
            error = null;
            return true;
        }

        var list = new List<Guid>(tokens.Count);
        foreach (var token in tokens)
        {
            if (!TryDecryptRequired(idEncryption, token, fieldName, out var parsed, out error))
            {
                ids = null;
                return false;
            }
            list.Add(parsed);
        }

        ids = list;
        error = null;
        return true;
    }

    public static string EncryptReq(IIdEncryptionService idEncryption, Guid id) =>
        id == Guid.Empty ? string.Empty : idEncryption.Encrypt(id);

    public static string? EncryptOpt(IIdEncryptionService idEncryption, Guid? id) =>
        id.HasValue && id.Value != Guid.Empty ? idEncryption.Encrypt(id.Value) : null;

    public static bool TryBindSessionFilter(
        IIdEncryptionService idEncryption,
        ApiTrainingSessionFilter? filter,
        out TrainingSessionFilter bound,
        out Error? error
    )
    {
        var f = filter ?? new ApiTrainingSessionFilter();
        if (
            !TryDecryptOptional(
                idEncryption,
                f.BranchId,
                nameof(f.BranchId),
                out var branchId,
                out error
            )
            || !TryDecryptOptional(
                idEncryption,
                f.GroupId,
                nameof(f.GroupId),
                out var groupId,
                out error
            )
            || !TryDecryptOptional(
                idEncryption,
                f.CoachStaffMemberId,
                nameof(f.CoachStaffMemberId),
                out var coachId,
                out error
            )
        )
        {
            bound = null!;
            return false;
        }

        bound = new TrainingSessionFilter(
            Page: Math.Max(1, f.Page),
            PageSize: Math.Clamp(f.PageSize, 1, 100),
            FromUtc: f.FromUtc,
            ToUtc: f.ToUtc,
            BranchId: branchId,
            GroupId: groupId,
            Status: f.Status,
            CoachStaffMemberId: coachId
        );
        error = null;
        return true;
    }

    public static AcademySetupSportWireResponse MapSetupSport(
        IIdEncryptionService codec,
        AcademySetupSportDto dto
    ) =>
        new(
            EncryptReq(codec, dto.SportId),
            dto.Code,
            dto.NameEn,
            dto.NameAr,
            dto.DescriptionEn,
            dto.DescriptionAr,
            dto.IsEnabled,
            dto.ActiveProgramsCount
        );

    public static SeasonWireResponse MapSeason(IIdEncryptionService codec, SeasonDto dto) =>
        new(
            EncryptReq(codec, dto.Id),
            dto.NameEn,
            dto.NameAr,
            dto.StartDate,
            dto.EndDate,
            dto.Status,
            dto.RowVersion
        );

    public static ProgramWireResponse MapProgram(IIdEncryptionService codec, ProgramDto dto) =>
        new(
            EncryptReq(codec, dto.Id),
            EncryptReq(codec, dto.SportId),
            EncryptOpt(codec, dto.DisciplineId),
            dto.Code,
            dto.NameEn,
            dto.NameAr,
            dto.DescriptionEn,
            dto.DescriptionAr,
            dto.MinAge,
            dto.MaxAge,
            dto.Level,
            dto.GenderCriteria,
            dto.Status,
            dto.Version,
            dto.GroupsCount
        );

    public static ExternalLocationWireResponse MapLocation(
        IIdEncryptionService codec,
        ExternalLocationDto dto
    ) =>
        new(
            EncryptReq(codec, dto.Id),
            EncryptOpt(codec, dto.BranchId),
            dto.NameEn,
            dto.NameAr,
            dto.Address,
            dto.ContactName,
            dto.ContactPhone,
            dto.Notes,
            dto.AvailabilityDisclaimer,
            dto.IsActive
        );

    public static ProgramOfferingWireResponse MapOffering(
        IIdEncryptionService codec,
        ProgramOfferingDto dto
    ) =>
        new(
            EncryptReq(codec, dto.Id),
            EncryptReq(codec, dto.ProgramId),
            EncryptReq(codec, dto.BranchId),
            EncryptReq(codec, dto.SeasonId),
            EncryptOpt(codec, dto.ExternalLocationId),
            dto.NameEn,
            dto.NameAr,
            dto.StartDate,
            dto.EndDate,
            dto.MaxCapacity,
            dto.MinCapacity,
            dto.EnrolledCount,
            EncryptOpt(codec, dto.CatalogPriceDefinitionId),
            dto.Status,
            dto.RowVersion
        );

    public static AthleteSportParticipationWireResponse MapParticipation(
        IIdEncryptionService codec,
        AthleteSportParticipationDto dto
    ) =>
        new(
            EncryptReq(codec, dto.Id),
            EncryptReq(codec, dto.AthleteProfileId),
            EncryptReq(codec, dto.SportId),
            dto.SportNameEn,
            dto.SportNameAr,
            EncryptOpt(codec, dto.DisciplineId),
            dto.DisciplineNameEn,
            dto.DisciplineNameAr,
            dto.SkillLevel,
            dto.JoinedDate,
            dto.IsActive
        );

    public static AthleteWireResponse MapAthlete(IIdEncryptionService codec, AthleteDto dto) =>
        new(
            EncryptReq(codec, dto.Id),
            EncryptReq(codec, dto.ContactId),
            EncryptReq(codec, dto.AthleteProfileId),
            EncryptOpt(codec, dto.GuardianContactId),
            EncryptOpt(codec, dto.PrimaryBranchId),
            dto.MembershipNumber,
            dto.PhoneNumber,
            dto.FirstNameEn,
            dto.LastNameEn,
            dto.FirstNameAr,
            dto.LastNameAr,
            dto.DateOfBirth,
            dto.Gender,
            dto.IsMinor,
            dto.NationalId,
            dto.GuardianName,
            dto.GuardianPhone,
            dto.GuardianRelationship,
            dto.EmergencyContactName,
            dto.EmergencyContactPhone,
            dto.MedicalClearanceSigned,
            dto.MedicalNotes,
            dto.GuardianConsentSigned,
            dto.IntakeDate,
            dto.Status,
            dto.Participations.Select(p => MapParticipation(codec, p)).ToList()
        );

    public static GuardianSummaryWireResponse MapGuardian(
        IIdEncryptionService codec,
        GuardianSummaryDto dto
    ) =>
        new(
            EncryptReq(codec, dto.GuardianContactId),
            dto.GuardianName,
            dto.GuardianPhone,
            dto.GuardianRelationship,
            dto.EnrolledAthletesCount
        );

    public static TrialRubricDto MapTrialRubric(IIdEncryptionService codec, TrialRubricDto dto)
    {
        if (
            !string.IsNullOrWhiteSpace(dto.SportId)
            && Guid.TryParse(dto.SportId, out var sportGuid)
            && sportGuid != Guid.Empty
        )
        {
            return dto with { SportId = codec.Encrypt(sportGuid) };
        }
        return dto;
    }

    public static TrialWireResponse MapTrial(IIdEncryptionService codec, TrialDto dto) =>
        new(
            EncryptReq(codec, dto.Id),
            EncryptReq(codec, dto.AthleteId),
            dto.AthleteNameEn,
            dto.AthleteNameAr,
            EncryptReq(codec, dto.OfferingId),
            dto.OfferingNameEn,
            dto.OfferingNameAr,
            dto.ScheduledDate,
            dto.ScheduledTime,
            dto.Status,
            EncryptOpt(codec, dto.EvaluatingCoachId),
            dto.TechnicalRecommendation,
            dto.RecommendedLevel,
            dto.TechnicalScore,
            dto.TechnicalNotes,
            dto.EvaluatedAt,
            dto.UserDecisionNotes,
            EncryptOpt(codec, dto.DecidedBy),
            dto.DecidedAt,
            dto.AthleteDateOfBirth,
            dto.AthleteCalculatedAge,
            dto.AthleteGender,
            dto.AthletePrimarySport,
            dto.OverallScore,
            EncryptRubricBreakdownJson(codec, dto.RubricBreakdownJson),
            EncryptOpt(codec, dto.SportId),
            dto.SportCode
        );

    public static EnrollmentWireResponse MapEnrollment(
        IIdEncryptionService codec,
        EnrollmentDto dto
    ) =>
        new(
            EncryptReq(codec, dto.Id),
            EncryptReq(codec, dto.AthleteId),
            dto.AthleteNameEn,
            dto.AthleteNameAr,
            EncryptReq(codec, dto.OfferingId),
            dto.OfferingNameEn,
            dto.OfferingNameAr,
            dto.EnrollmentDate,
            dto.Status,
            EncryptOpt(codec, dto.CatalogPriceId),
            dto.PriceAmount,
            dto.PriceCurrency,
            dto.BillingStatus,
            dto.FinanceInvoiceReference,
            dto.Notes,
            EncryptOpt(codec, dto.PayerContactId),
            EncryptOpt(codec, dto.TrialId),
            dto.AthleteDateOfBirth,
            dto.AthleteExactAge,
            dto.AthleteCompetitionAge,
            dto.IsAgeOverride,
            dto.SettlementMode,
            dto.ExternalSettlementStatus,
            dto.ExternalSettlementReference,
            dto.ExternalSettlementConfirmedAtUtc
        );

    public static AcademyFeesReceivablesWireResponse MapFeesReceivables(
        IIdEncryptionService codec,
        AcademyFeesReceivablesResponse dto
    ) =>
        new(
            dto.Items.Select(item => new AcademyFeeReceivableItemWireResponse(
                    EncryptReq(codec, item.EnrollmentId),
                    EncryptReq(codec, item.AthleteId),
                    item.AthleteNameEn,
                    item.AthleteNameAr,
                    EncryptReq(codec, item.OfferingId),
                    item.OfferingNameEn,
                    item.OfferingNameAr,
                    EncryptReq(codec, item.ProgramId),
                    item.ProgramNameEn,
                    item.ProgramNameAr,
                    EncryptReq(codec, item.BranchId),
                    item.EnrollmentDate,
                    item.EnrollmentStatus,
                    item.BillingStatus,
                    item.QuoteAmount,
                    item.PriceCurrency,
                    item.FinanceInvoiceReference,
                    item.FinanceInvoiceStatus,
                    item.TotalInvoicedAmount,
                    item.PaidAmount,
                    item.OutstandingAmount,
                    item.IssuedAtUtc,
                    item.DueAtUtc,
                    item.IsOverdue,
                    item.DaysOverdue,
                    EncryptOpt(codec, item.PayerContactId),
                    item.Notes,
                    item.Allocations.Select(a => new AcademyPaymentAllocationDto(
                            EncryptReq(codec, a.PaymentId),
                            a.PaymentNumber,
                            a.Amount,
                            a.CurrencyCode,
                            a.AllocatedAtUtc,
                            a.ReceiptNumber
                        ))
                        .ToList(),
                    item.SettlementMode,
                    item.ExternalSettlementStatus,
                    item.ExternalSettlementReference,
                    item.ExternalSettlementConfirmedAtUtc
                ))
                .ToList(),
            dto.Summaries,
            dto.TotalCount,
            dto.Page,
            dto.PageSize,
            dto.AsOfUtc,
            dto.BlockedCapabilities
        );

    public static AcademyOperationalMetricsWireResponse MapOperationalMetrics(
        IIdEncryptionService codec,
        AcademyOperationalMetricsResponse dto
    ) =>
        new(
            dto.TotalRegisteredAthletes,
            dto.UniqueAthletesWithEnrollments,
            dto.TotalEnrollmentsCount,
            dto.ActiveEnrollmentsCount,
            dto.TotalUniqueAthletes,
            dto.MultiSportAthletesCount,
            dto.EnrollmentsByStatus,
            dto.EnrollmentsBySport.Select(s => new SportEnrollmentMetricWireResponse(
                    EncryptReq(codec, s.SportId),
                    s.SportNameEn,
                    s.SportNameAr,
                    s.EnrollmentCount,
                    s.UniqueAthletesCount
                ))
                .ToList(),
            dto.EnrollmentsByProgram.Select(p => new ProgramEnrollmentMetricWireResponse(
                    EncryptReq(codec, p.ProgramId),
                    p.ProgramNameEn,
                    p.ProgramNameAr,
                    p.EnrollmentCount
                ))
                .ToList(),
            dto.EnrollmentsByBranch.Select(b => new BranchEnrollmentMetricWireResponse(
                    EncryptReq(codec, b.BranchId),
                    b.EnrollmentCount,
                    b.UniqueAthletesCount
                ))
                .ToList(),
            dto.EnrollmentsBySeason.Select(s => new SeasonEnrollmentMetricWireResponse(
                    EncryptReq(codec, s.SeasonId),
                    s.SeasonNameEn,
                    s.SeasonNameAr,
                    s.EnrollmentCount
                ))
                .ToList(),
            new GroupUtilizationMetricWireResponse(
                dto.GroupCapacityUtilization.TotalGroups,
                dto.GroupCapacityUtilization.TotalCapacity,
                dto.GroupCapacityUtilization.TotalActiveMembers,
                dto.GroupCapacityUtilization.AverageFillRatePercent,
                dto.GroupCapacityUtilization.Groups.Select(g => new GroupDetailMetricWireResponse(
                        EncryptReq(codec, g.GroupId),
                        g.GroupNameEn,
                        g.GroupNameAr,
                        EncryptReq(codec, g.OfferingId),
                        g.OfferingNameEn,
                        g.OfferingNameAr,
                        EncryptReq(codec, g.BranchId),
                        g.MinCapacity,
                        g.MaxCapacity,
                        g.ActiveMembers,
                        g.FillRatePercent,
                        g.Status
                    ))
                    .ToList()
            ),
            dto.TrialFunnel,
            dto.FinancialReceivables,
            new MetricFreshnessMetadataWireResponse(
                dto.Metadata.AsOfUtc,
                dto.Metadata.TimeBoundaryStartUtc,
                dto.Metadata.TimeBoundaryEndUtc,
                EncryptReq(codec, dto.Metadata.TenantId),
                dto.Metadata.ScopedBranchIds.Select(codec.Encrypt).ToList(),
                dto.Metadata.DenominatorRules
            ),
            dto.SessionMetrics
        );

    public static GroupCoachWireResponse MapGroupCoach(
        IIdEncryptionService codec,
        GroupCoachDto dto
    ) =>
        new(
            EncryptReq(codec, dto.Id),
            EncryptReq(codec, dto.GroupId),
            EncryptReq(codec, dto.StaffMemberId),
            dto.StaffFullName,
            dto.StaffEmail,
            dto.Role,
            dto.AssignedDate,
            dto.UnassignedDate,
            dto.IsActive
        );

    public static TrainingGroupWireResponse MapGroup(
        IIdEncryptionService codec,
        TrainingGroupDto dto
    ) =>
        new(
            EncryptReq(codec, dto.Id),
            EncryptReq(codec, dto.OfferingId),
            dto.OfferingNameEn,
            dto.OfferingNameAr,
            EncryptOpt(codec, dto.BranchId),
            dto.NameEn,
            dto.NameAr,
            dto.Code,
            dto.MinCapacity,
            dto.MaxCapacity,
            dto.ActiveMemberCount,
            dto.Status,
            dto.ScheduleDescriptionEn,
            dto.ScheduleDescriptionAr,
            dto.Coaches?.Select(c => MapGroupCoach(codec, c)).ToList(),
            dto.ScheduleDaysOfWeek,
            dto.ScheduleStartTime,
            dto.ScheduleEndTime,
            dto.ScheduleTimeZoneId,
            dto.MinAge,
            dto.MaxAge,
            dto.SeasonReferenceYear,
            dto.CapacityStatus,
            dto.RowVersion
        );

    public static GroupMembershipWireResponse MapMembership(
        IIdEncryptionService codec,
        GroupMembershipDto dto
    ) =>
        new(
            EncryptReq(codec, dto.Id),
            EncryptReq(codec, dto.GroupId),
            dto.GroupNameEn,
            dto.GroupNameAr,
            EncryptReq(codec, dto.EnrollmentId),
            EncryptReq(codec, dto.AthleteId),
            dto.AthleteNameEn,
            dto.AthleteNameAr,
            dto.StartDate,
            dto.EndDate,
            dto.Status,
            dto.TransferReason,
            dto.RowVersion
        );

    public static GroupRosterItemWireResponse MapRosterItem(
        IIdEncryptionService codec,
        GroupRosterItemDto dto
    ) =>
        new(
            EncryptReq(codec, dto.MembershipId),
            EncryptReq(codec, dto.AthleteId),
            dto.AthleteNameEn,
            dto.AthleteNameAr,
            dto.DateOfBirth,
            dto.Gender,
            EncryptReq(codec, dto.EnrollmentId),
            dto.EnrollmentStatus,
            dto.StartDate,
            dto.Status,
            dto.GuardianNameEn,
            dto.EmergencyPhone,
            dto.EmergencyContactName,
            dto.EmergencyContactPhone
        );

    public static AvailableCoachWireResponse MapAvailableCoach(
        IIdEncryptionService codec,
        AvailableCoachDto dto
    ) =>
        new(
            EncryptReq(codec, dto.StaffMemberId),
            dto.FullName,
            dto.Email,
            EncryptReq(codec, dto.SportId),
            dto.SportNameEn,
            dto.SportNameAr,
            dto.QualificationLevel,
            dto.LicenseExpiryDate
        );

    public static TrainingSessionWireResponse MapSession(
        IIdEncryptionService codec,
        TrainingSessionDto dto
    ) =>
        new(
            EncryptReq(codec, dto.Id),
            EncryptReq(codec, dto.GroupId),
            dto.GroupNameEn,
            dto.GroupNameAr,
            EncryptReq(codec, dto.OfferingId),
            dto.OfferingNameEn,
            dto.OfferingNameAr,
            EncryptReq(codec, dto.BranchId),
            dto.StartUtc,
            dto.EndUtc,
            dto.TimeZoneId,
            dto.ObjectivesEn,
            dto.ObjectivesAr,
            dto.LocationMode,
            EncryptOpt(codec, dto.ExternalLocationId),
            dto.LocationNameEn,
            dto.LocationNameAr,
            dto.PartnerReservationReference,
            EncryptOpt(codec, dto.VenueReservationId),
            dto.Status,
            dto.CancellationReason,
            dto.Coaches.Select(c => new SessionCoachWireResponse(
                    EncryptReq(codec, c.StaffMemberId),
                    c.FullName,
                    c.IsSubstitute
                ))
                .ToList(),
            dto.Version,
            dto.CreatedAt,
            dto.ModifiedAt
        );

    public static TrainingSessionsPageWireResponse MapSessionsPage(
        IIdEncryptionService codec,
        TrainingSessionsPage page
    ) =>
        new(
            page.Items.Select(s => MapSession(codec, s)).ToList(),
            page.TotalCount,
            page.Page,
            page.PageSize
        );

    public static TrainingSessionGroupContextWireResponse MapSessionGroupContext(
        IIdEncryptionService codec,
        TrainingSessionGroupContextDto dto
    ) =>
        new(
            EncryptReq(codec, dto.BranchId),
            dto.BranchName,
            dto.TimeZoneId,
            EncryptReq(codec, dto.SportId)
        );

    public static AttendanceRecordWireResponse MapAttendanceRecord(
        IIdEncryptionService codec,
        AttendanceRecord rec
    ) =>
        new(
            EncryptReq(codec, rec.AthleteId),
            rec.Status,
            rec.Reason,
            EncryptReq(codec, rec.RecordedBy),
            rec.RecordedAtUtc,
            rec.Version
        );

    public static AttendanceRegisterWireResponse MapAttendanceRegister(
        IIdEncryptionService codec,
        AttendanceRegister reg
    ) =>
        new(
            MapSession(codec, reg.Session),
            reg.CanRecord,
            reg.CanCorrect,
            reg.Rows.Select(r => new AttendanceRowWireResponse(
                    EncryptReq(codec, r.AthleteId),
                    r.DisplayNameEn,
                    r.DisplayNameAr,
                    r.IsEligible,
                    r.Attendance != null ? MapAttendanceRecord(codec, r.Attendance) : null
                ))
                .ToList()
        );

    public static AttendanceHistoryEntryWireResponse MapAttendanceHistoryEntry(
        IIdEncryptionService codec,
        AttendanceHistoryEntry entry
    ) =>
        new(
            EncryptReq(codec, entry.ActorId),
            entry.ChangedAtUtc,
            entry.CorrectionReason,
            MapAttendanceRecord(codec, entry.Before),
            MapAttendanceRecord(codec, entry.After)
        );

    private static string? EncryptRubricBreakdownJson(IIdEncryptionService codec, string? rawJson)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            return rawJson;
        }

        try
        {
            var node = JsonNode.Parse(rawJson);
            if (
                node is JsonObject obj
                && obj["sportId"] is JsonValue val
                && val.TryGetValue<string>(out var sportIdStr)
                && Guid.TryParse(sportIdStr, out var sportGuid)
                && sportGuid != Guid.Empty
            )
            {
                obj["sportId"] = codec.Encrypt(sportGuid);
                return obj.ToJsonString();
            }
        }
        catch (JsonException)
        {
            // Keep stored JSON unchanged if malformed
        }

        return rawJson;
    }
}

public sealed class ApiTrainingSessionFilter
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 25;
    public DateTime? FromUtc { get; init; }
    public DateTime? ToUtc { get; init; }
    public string? BranchId { get; init; }
    public string? GroupId { get; init; }
    public TrainingSessionStatus? Status { get; init; }
    public string? CoachStaffMemberId { get; init; }
}

public sealed record AcademySetupSportWireResponse(
    string SportId,
    string Code,
    string NameEn,
    string NameAr,
    string? DescriptionEn,
    string? DescriptionAr,
    bool IsEnabled,
    int ActiveProgramsCount
);

public sealed record SeasonWireResponse(
    string Id,
    string NameEn,
    string NameAr,
    DateOnly StartDate,
    DateOnly EndDate,
    string Status,
    string? RowVersion = null
);

public sealed record ProgramWireResponse(
    string Id,
    string SportId,
    string? DisciplineId,
    string Code,
    string NameEn,
    string NameAr,
    string? DescriptionEn,
    string? DescriptionAr,
    int MinAge,
    int MaxAge,
    string Level,
    string GenderCriteria,
    string Status,
    int Version,
    int GroupsCount = 0
);

public sealed record ExternalLocationWireResponse(
    string Id,
    string? BranchId,
    string NameEn,
    string NameAr,
    string? Address,
    string? ContactName,
    string? ContactPhone,
    string? Notes,
    string AvailabilityDisclaimer,
    bool IsActive
);

public sealed record ProgramOfferingWireResponse(
    string Id,
    string ProgramId,
    string BranchId,
    string SeasonId,
    string? ExternalLocationId,
    string NameEn,
    string NameAr,
    DateOnly StartDate,
    DateOnly EndDate,
    int MaxCapacity,
    int MinCapacity,
    int EnrolledCount,
    string? CatalogPriceDefinitionId,
    string Status,
    string? RowVersion = null
);

public sealed record AthleteSportParticipationWireResponse(
    string Id,
    string AthleteProfileId,
    string SportId,
    string SportNameEn,
    string SportNameAr,
    string? DisciplineId,
    string? DisciplineNameEn,
    string? DisciplineNameAr,
    string SkillLevel,
    DateOnly JoinedDate,
    bool IsActive
);

public sealed record AthleteWireResponse(
    string Id,
    string ContactId,
    string AthleteProfileId,
    string? GuardianContactId,
    string? PrimaryBranchId,
    string MembershipNumber,
    [property: AstraSensitive] string? PhoneNumber,
    string FirstNameEn,
    string LastNameEn,
    string FirstNameAr,
    string LastNameAr,
    DateOnly DateOfBirth,
    string Gender,
    bool IsMinor,
    [property: AstraSensitive] string? NationalId,
    string? GuardianName,
    [property: AstraSensitive] string? GuardianPhone,
    string? GuardianRelationship,
    string? EmergencyContactName,
    [property: AstraSensitive] string? EmergencyContactPhone,
    bool MedicalClearanceSigned,
    [property: AstraSensitive] string? MedicalNotes,
    bool GuardianConsentSigned,
    DateOnly IntakeDate,
    string Status,
    IReadOnlyList<AthleteSportParticipationWireResponse> Participations
);

public sealed record GuardianSummaryWireResponse(
    string GuardianContactId,
    string GuardianName,
    [property: AstraSensitive] string GuardianPhone,
    string GuardianRelationship,
    int EnrolledAthletesCount
);

public sealed record TrialWireResponse(
    string Id,
    string AthleteId,
    string? AthleteNameEn,
    string? AthleteNameAr,
    string OfferingId,
    string? OfferingNameEn,
    string? OfferingNameAr,
    DateOnly ScheduledDate,
    string? ScheduledTime,
    string Status,
    string? EvaluatingCoachId,
    string? TechnicalRecommendation,
    string? RecommendedLevel,
    int? TechnicalScore,
    string? TechnicalNotes,
    DateTimeOffset? EvaluatedAt,
    string? UserDecisionNotes,
    string? DecidedBy,
    DateTimeOffset? DecidedAt,
    DateOnly? AthleteDateOfBirth,
    int? AthleteCalculatedAge,
    string? AthleteGender,
    string? AthletePrimarySport,
    decimal? OverallScore,
    string? RubricBreakdownJson,
    string? SportId,
    string? SportCode
);

public sealed record EnrollmentWireResponse(
    string Id,
    string AthleteId,
    string? AthleteNameEn,
    string? AthleteNameAr,
    string OfferingId,
    string? OfferingNameEn,
    string? OfferingNameAr,
    DateOnly EnrollmentDate,
    string Status,
    string? CatalogPriceId,
    decimal PriceAmount,
    string PriceCurrency,
    string BillingStatus,
    string? FinanceInvoiceReference,
    string? Notes,
    string? PayerContactId,
    string? TrialId,
    DateOnly? AthleteDateOfBirth,
    int? AthleteExactAge,
    int? AthleteCompetitionAge,
    bool IsAgeOverride,
    CommercialSettlementMode SettlementMode = CommercialSettlementMode.NativeFinance,
    ExternalSettlementStatus ExternalSettlementStatus = ExternalSettlementStatus.NotApplicable,
    string? ExternalSettlementReference = null,
    DateTime? ExternalSettlementConfirmedAtUtc = null
);

public sealed record AcademyFeeReceivableItemWireResponse(
    string EnrollmentId,
    string AthleteId,
    string? AthleteNameEn,
    string? AthleteNameAr,
    string OfferingId,
    string OfferingNameEn,
    string OfferingNameAr,
    string ProgramId,
    string ProgramNameEn,
    string? ProgramNameAr,
    string BranchId,
    DateOnly EnrollmentDate,
    string EnrollmentStatus,
    string BillingStatus,
    decimal QuoteAmount,
    string PriceCurrency,
    string? FinanceInvoiceReference,
    string? FinanceInvoiceStatus,
    decimal TotalInvoicedAmount,
    decimal PaidAmount,
    decimal OutstandingAmount,
    DateTime? IssuedAtUtc,
    DateTime? DueAtUtc,
    bool IsOverdue,
    int DaysOverdue,
    string? PayerContactId,
    string? Notes,
    IReadOnlyList<AcademyPaymentAllocationDto> Allocations,
    CommercialSettlementMode SettlementMode = CommercialSettlementMode.NativeFinance,
    ExternalSettlementStatus ExternalSettlementStatus = ExternalSettlementStatus.NotApplicable,
    string? ExternalSettlementReference = null,
    DateTime? ExternalSettlementConfirmedAtUtc = null
);

public sealed record AcademyFeesReceivablesWireResponse(
    IReadOnlyList<AcademyFeeReceivableItemWireResponse> Items,
    IReadOnlyList<AcademyFeesSummaryByCurrencyDto> Summaries,
    int TotalCount,
    int Page,
    int PageSize,
    DateTime AsOfUtc,
    IReadOnlyList<string> BlockedCapabilities
);

public sealed record SportEnrollmentMetricWireResponse(
    string SportId,
    string SportNameEn,
    string SportNameAr,
    int EnrollmentCount,
    int UniqueAthletesCount
);

public sealed record ProgramEnrollmentMetricWireResponse(
    string ProgramId,
    string ProgramNameEn,
    string ProgramNameAr,
    int EnrollmentCount
);

public sealed record BranchEnrollmentMetricWireResponse(
    string BranchId,
    int EnrollmentCount,
    int UniqueAthletesCount
);

public sealed record SeasonEnrollmentMetricWireResponse(
    string SeasonId,
    string SeasonNameEn,
    string SeasonNameAr,
    int EnrollmentCount
);

public sealed record GroupDetailMetricWireResponse(
    string GroupId,
    string GroupNameEn,
    string GroupNameAr,
    string OfferingId,
    string OfferingNameEn,
    string OfferingNameAr,
    string BranchId,
    int MinCapacity,
    int MaxCapacity,
    int ActiveMembers,
    decimal FillRatePercent,
    string Status
);

public sealed record GroupUtilizationMetricWireResponse(
    int TotalGroups,
    int TotalCapacity,
    int TotalActiveMembers,
    decimal AverageFillRatePercent,
    IReadOnlyList<GroupDetailMetricWireResponse> Groups
);

public sealed record MetricFreshnessMetadataWireResponse(
    DateTime AsOfUtc,
    DateTime? TimeBoundaryStartUtc,
    DateTime? TimeBoundaryEndUtc,
    string TenantId,
    IReadOnlyList<string> ScopedBranchIds,
    IReadOnlyDictionary<string, string> DenominatorRules
);

public sealed record AcademyOperationalMetricsWireResponse(
    int TotalRegisteredAthletes,
    int UniqueAthletesWithEnrollments,
    int TotalEnrollmentsCount,
    int ActiveEnrollmentsCount,
    int TotalUniqueAthletes,
    int MultiSportAthletesCount,
    IReadOnlyDictionary<string, int> EnrollmentsByStatus,
    IReadOnlyList<SportEnrollmentMetricWireResponse> EnrollmentsBySport,
    IReadOnlyList<ProgramEnrollmentMetricWireResponse> EnrollmentsByProgram,
    IReadOnlyList<BranchEnrollmentMetricWireResponse> EnrollmentsByBranch,
    IReadOnlyList<SeasonEnrollmentMetricWireResponse> EnrollmentsBySeason,
    GroupUtilizationMetricWireResponse GroupCapacityUtilization,
    TrialFunnelMetricDto TrialFunnel,
    FinancialReceivablesSnapshotDto FinancialReceivables,
    MetricFreshnessMetadataWireResponse Metadata,
    SessionAttendanceMetricsDto? SessionMetrics
);

public sealed record GroupCoachWireResponse(
    string Id,
    string GroupId,
    string StaffMemberId,
    string? StaffFullName,
    string? StaffEmail,
    string Role,
    DateOnly AssignedDate,
    DateOnly? UnassignedDate,
    bool IsActive
);

public sealed record TrainingGroupWireResponse(
    string Id,
    string OfferingId,
    string? OfferingNameEn,
    string? OfferingNameAr,
    string? BranchId,
    string NameEn,
    string NameAr,
    string? Code,
    int MinCapacity,
    int MaxCapacity,
    int ActiveMemberCount,
    string Status,
    string? ScheduleDescriptionEn,
    string? ScheduleDescriptionAr,
    IReadOnlyList<GroupCoachWireResponse>? Coaches,
    IReadOnlyList<int>? ScheduleDaysOfWeek,
    string? ScheduleStartTime,
    string? ScheduleEndTime,
    string? ScheduleTimeZoneId,
    int? MinAge,
    int? MaxAge,
    int? SeasonReferenceYear,
    string? CapacityStatus,
    string? RowVersion
);

public sealed record GroupMembershipWireResponse(
    string Id,
    string GroupId,
    string? GroupNameEn,
    string? GroupNameAr,
    string EnrollmentId,
    string AthleteId,
    string? AthleteNameEn,
    string? AthleteNameAr,
    DateOnly StartDate,
    DateOnly? EndDate,
    string Status,
    string? TransferReason,
    string? RowVersion
);

public sealed record GroupRosterItemWireResponse(
    string MembershipId,
    string AthleteId,
    string? AthleteNameEn,
    string? AthleteNameAr,
    DateOnly? DateOfBirth,
    string? Gender,
    string EnrollmentId,
    string EnrollmentStatus,
    DateOnly StartDate,
    string Status,
    string? GuardianNameEn,
    [property: AstraSensitive] string? EmergencyPhone,
    string? EmergencyContactName,
    [property: AstraSensitive] string? EmergencyContactPhone
);

public sealed record AvailableCoachWireResponse(
    string StaffMemberId,
    string FullName,
    string? Email,
    string SportId,
    string SportNameEn,
    string SportNameAr,
    string? QualificationLevel,
    DateOnly? LicenseExpiryDate
);

public sealed record SessionCoachWireResponse(
    string StaffMemberId,
    string FullName,
    bool IsSubstitute
);

public sealed record TrainingSessionWireResponse(
    string Id,
    string GroupId,
    string GroupNameEn,
    string GroupNameAr,
    string OfferingId,
    string OfferingNameEn,
    string OfferingNameAr,
    string BranchId,
    DateTime StartUtc,
    DateTime EndUtc,
    string TimeZoneId,
    string? ObjectivesEn,
    string? ObjectivesAr,
    string LocationMode,
    string? ExternalLocationId,
    string? LocationNameEn,
    string? LocationNameAr,
    string? PartnerReservationReference,
    string? VenueReservationId,
    string Status,
    string? CancellationReason,
    IReadOnlyList<SessionCoachWireResponse> Coaches,
    string Version,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);

public sealed record TrainingSessionsPageWireResponse(
    IReadOnlyList<TrainingSessionWireResponse> Items,
    int TotalCount,
    int Page,
    int PageSize
);

public sealed record TrainingSessionGroupContextWireResponse(
    string BranchId,
    string BranchName,
    string? TimeZoneId,
    string SportId
);

public sealed record AttendanceRecordWireResponse(
    string AthleteId,
    string Status,
    string? Reason,
    string RecordedBy,
    DateTime RecordedAtUtc,
    string Version
);

public sealed record AttendanceRowWireResponse(
    string AthleteId,
    string DisplayNameEn,
    string DisplayNameAr,
    bool IsEligible,
    AttendanceRecordWireResponse? Attendance
);

public sealed record AttendanceRegisterWireResponse(
    TrainingSessionWireResponse Session,
    bool CanRecord,
    bool CanCorrect,
    IReadOnlyList<AttendanceRowWireResponse> Rows
);

public sealed record BulkAttendanceWireResponse(
    IReadOnlyList<AttendanceRecordWireResponse> Records
);

public sealed record AttendanceHistoryEntryWireResponse(
    string ActorId,
    DateTime ChangedAtUtc,
    string CorrectionReason,
    AttendanceRecordWireResponse Before,
    AttendanceRecordWireResponse After
);
