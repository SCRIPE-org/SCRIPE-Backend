using System.Text;
using Academy.Application.Abstractions;
using Academy.Application.Security;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DataExchange;

namespace Academy.Application.Queries;

/// <summary>
/// Handler for Governed Operational CSV exports (A8).
/// Enforces:
/// 1. Strict dataset validation (fail closed 422 on unknown dataset) and per-dataset PBAC gates.
/// 2. Strict tenant, operational branch scope, and coach assignment boundaries.
/// 3. Encrypted external IDs via IIdEncryptionService (never exposes plaintext GUIDs).
/// 4. Field-level security (IRestrictedFieldsResolver) and safeguarding masking for minors.
/// 5. OWASP CSV formula injection neutralization via CsvFormulaGuard + UTF-8 BOM.
/// </summary>
public sealed class ExportAcademyOperationalDataQueryHandler
    : IRequestHandler<ExportAcademyOperationalDataQuery, Result<ExportCsvResultDto>>
{
    private readonly IAcademyRepository<AcademyEnrollment> _enrollmentRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly IAcademyRepository<AcademyProgram> _programRepository;
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly IAcademyRepository<TrainingGroup> _groupRepository;
    private readonly IAcademyRepository<GroupMembership> _membershipRepository;
    private readonly IAcademyRepository<AcademyTrial> _trialRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver _scopeResolver;
    private readonly IAcademyAssignmentScopeGuard _assignmentScopeGuard;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;
    private readonly IIdEncryptionService _idEncryption;

    public ExportAcademyOperationalDataQueryHandler(
        IAcademyRepository<AcademyEnrollment> enrollmentRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        IAcademyRepository<AcademyProgram> programRepository,
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyRepository<TrainingGroup> groupRepository,
        IAcademyRepository<GroupMembership> membershipRepository,
        IAcademyRepository<AcademyTrial> trialRepository,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver scopeResolver,
        IAcademyAssignmentScopeGuard assignmentScopeGuard,
        IRestrictedFieldsResolver restrictedFieldsResolver,
        IIdEncryptionService idEncryption
    )
    {
        _enrollmentRepository = enrollmentRepository;
        _offeringRepository = offeringRepository;
        _programRepository = programRepository;
        _athleteRepository = athleteRepository;
        _groupRepository = groupRepository;
        _membershipRepository = membershipRepository;
        _trialRepository = trialRepository;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
        _assignmentScopeGuard = assignmentScopeGuard;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _idEncryption = idEncryption;
    }

    public async Task<Result<ExportCsvResultDto>> Handle(
        ExportAcademyOperationalDataQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.TenantId == null || _currentUser.TenantId == Guid.Empty)
        {
            return Result.Failure<ExportCsvResultDto>(
                Error.Unauthorized("A valid tenant context is required.")
            );
        }

        var normalizedDataset = request.Dataset?.Trim().ToLowerInvariant();
        if (normalizedDataset is not ("athletes" or "enrollments" or "groups" or "trials"))
        {
            return Result.Failure<ExportCsvResultDto>(
                Error.Validation(
                    "Academy.Export.InvalidDataset",
                    "Dataset must be one of: athletes, enrollments, groups, trials."
                )
            );
        }

        var (requiredPermission, resourceName) = normalizedDataset switch
        {
            "athletes" => ("academy-athletes.view", "academy-athletes"),
            "groups" => ("academy-groups.view", "academy-groups"),
            "trials" => ("academy-trials.view", "academy-trials"),
            _ => ("academy-enrollments.view", "academy-enrollments"),
        };

        if (!_currentUser.IsSystemProtectedAdmin && !_currentUser.HasPermission(requiredPermission))
        {
            return Result.Failure<ExportCsvResultDto>(
                Error.Forbidden(
                    $"Permission '{requiredPermission}' is required to export '{normalizedDataset}'."
                )
            );
        }

        if (!_currentUser.IsSystemProtectedAdmin && _scopeResolver == null)
        {
            return Result.Failure<ExportCsvResultDto>(
                Error.Forbidden("Operational branch scope access resolver is required.")
            );
        }

        if (_idEncryption == null)
        {
            return Result.Failure<ExportCsvResultDto>(
                Error.Forbidden("ID encryption service is required for operational CSV exports.")
            );
        }

        var tenantId = _currentUser.TenantId.Value;

        // 1. Branch authorization check
        if (
            request.BranchId.HasValue
            && request.BranchId.Value != Guid.Empty
            && !_currentUser.IsSystemProtectedAdmin
        )
        {
            if (
                !await _scopeResolver!.CanAccessBranchAsync(
                    tenantId,
                    request.BranchId.Value,
                    "branches.scope-override",
                    ct
                )
            )
            {
                return Result.Failure<ExportCsvResultDto>(
                    Error.Forbidden("Access to export data for this branch is not authorized.")
                );
            }
        }

        // 2. Discover accessible offerings
        var allOfferings = await _offeringRepository.FindAsync(
            o => o.TenantId == tenantId && !o.IsDeleted,
            ct
        );
        List<ProgramOffering> accessibleOfferings;
        if (_currentUser.IsSystemProtectedAdmin)
        {
            accessibleOfferings = allOfferings.ToList();
        }
        else
        {
            var candidateBranches = allOfferings.Select(o => o.BranchId).Distinct().ToList();
            var allowedBranches =
                candidateBranches.Count == 0
                    ? new HashSet<Guid>()
                    : (
                        await _scopeResolver!.GetAccessibleBranchIdsAsync(
                            tenantId,
                            candidateBranches,
                            "branches.scope-override",
                            ct
                        )
                    ).ToHashSet();
            accessibleOfferings = allOfferings
                .Where(o => allowedBranches.Contains(o.BranchId))
                .ToList();
        }

        if (request.BranchId.HasValue && request.BranchId.Value != Guid.Empty)
        {
            accessibleOfferings = accessibleOfferings
                .Where(o => o.BranchId == request.BranchId.Value)
                .ToList();
        }

        if (request.ProgramId.HasValue && request.ProgramId.Value != Guid.Empty)
        {
            accessibleOfferings = accessibleOfferings
                .Where(o => o.ProgramId == request.ProgramId.Value)
                .ToList();
        }

        if (request.SeasonId.HasValue && request.SeasonId.Value != Guid.Empty)
        {
            accessibleOfferings = accessibleOfferings
                .Where(o => o.SeasonId == request.SeasonId.Value)
                .ToList();
        }

        var offeringIds = accessibleOfferings.Select(o => o.Id).ToHashSet();
        var offeringLookup = accessibleOfferings.ToDictionary(o => o.Id);

        var programIds = accessibleOfferings.Select(o => o.ProgramId).Distinct().ToHashSet();
        var programs = (
            await _programRepository.FindAsync(
                p => p.TenantId == tenantId && !p.IsDeleted && programIds.Contains(p.Id),
                ct
            )
        ).ToDictionary(p => p.Id);

        var restrictedFields =
            _restrictedFieldsResolver != null
                ? await _restrictedFieldsResolver.GetRestrictedFieldsAsync(resourceName, ct)
                : new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        bool IsRestricted(string field) => restrictedFields.Contains(field);

        IReadOnlySet<Guid>? assignedAthleteIds = null;
        HashSet<Guid>? assignedGroupIds = null;
        var exportExpansion = string.Equals(
            normalizedDataset,
            "enrollments",
            StringComparison.OrdinalIgnoreCase
        )
            ? null
            : SessionAccessPolicy.ViewAll;
        if (
            !_currentUser.IsSystemProtectedAdmin
            && _assignmentScopeGuard != null
            && _assignmentScopeGuard.IsAssignmentRestricted(
                requiredPermission,
                expansionPermission: exportExpansion
            )
        )
        {
            assignedAthleteIds = await _assignmentScopeGuard.GetAssignedAthleteIdsAsync(
                tenantId,
                ct
            );
            assignedGroupIds = (
                await _assignmentScopeGuard.GetAssignedGroupIdsAsync(tenantId, ct)
            ).ToHashSet();
        }

        var sb = new StringBuilder();
        sb.Append('\uFEFF'); // UTF-8 BOM
        int rowCount = 0;

        switch (normalizedDataset)
        {
            case "athletes":
            {
                sb.AppendLine(
                    "AthleteId,FirstNameEn,LastNameEn,FirstNameAr,LastNameAr,Gender,YearOfBirth,MedicalClearance,Status"
                );
                var enrollments = await _enrollmentRepository.FindAsync(
                    e =>
                        e.TenantId == tenantId
                        && !e.IsDeleted
                        && offeringIds.Contains(e.OfferingId),
                    ct
                );
                if (assignedAthleteIds != null)
                {
                    enrollments = enrollments
                        .Where(e => assignedAthleteIds.Contains(e.AthleteId))
                        .ToList();
                }

                var athleteIds = enrollments
                    .Select(e => e.AthleteId)
                    .Distinct()
                    .Take(1000)
                    .ToHashSet();
                var athletes = await _athleteRepository.FindAsync(
                    a => a.TenantId == tenantId && !a.IsDeleted && athleteIds.Contains(a.Id),
                    ct
                );

                foreach (var a in athletes.Take(1000))
                {
                    // Strict Youth Safeguarding: NO guardian phone numbers, email addresses, national ID, or medical notes in CSV export
                    sb.Append(Sanitize(_idEncryption.Encrypt(a.Id))).Append(',');
                    sb.Append(Sanitize(IsRestricted("firstNameEn") ? "[REDACTED]" : a.FirstNameEn))
                        .Append(',');
                    sb.Append(Sanitize(IsRestricted("lastNameEn") ? "[REDACTED]" : a.LastNameEn))
                        .Append(',');
                    sb.Append(Sanitize(IsRestricted("firstNameAr") ? "[REDACTED]" : a.FirstNameAr))
                        .Append(',');
                    sb.Append(Sanitize(IsRestricted("lastNameAr") ? "[REDACTED]" : a.LastNameAr))
                        .Append(',');
                    sb.Append(Sanitize(IsRestricted("gender") ? "[REDACTED]" : a.Gender))
                        .Append(',');
                    sb.Append(
                            IsRestricted("dateOfBirth") || IsRestricted("yearOfBirth")
                                ? "[REDACTED]"
                                : a.DateOfBirth.Year.ToString()
                        )
                        .Append(',');
                    sb.Append(
                            Sanitize(
                                IsRestricted("medicalClearanceSigned")
                                    ? "[REDACTED]"
                                    : (a.MedicalClearanceSigned ? "Signed" : "Pending")
                            )
                        )
                        .Append(',');
                    sb.Append(Sanitize(IsRestricted("status") ? "[REDACTED]" : a.Status));
                    sb.AppendLine();
                    rowCount++;
                }
                break;
            }

            case "groups":
            {
                sb.AppendLine(
                    "GroupId,GroupNameEn,GroupNameAr,OfferingName,BranchId,MinCapacity,MaxCapacity,ActiveMembers,FillRatePercent,Status"
                );
                var groups = (
                    await _groupRepository.FindAsync(
                        g =>
                            g.TenantId == tenantId
                            && !g.IsDeleted
                            && offeringIds.Contains(g.OfferingId),
                        ct
                    )
                )
                    .Where(g => assignedGroupIds == null || assignedGroupIds.Contains(g.Id))
                    .Take(1000)
                    .ToList();
                var groupIds = groups.Select(g => g.Id).ToHashSet();
                var memberships = await _membershipRepository.FindAsync(
                    m =>
                        m.TenantId == tenantId
                        && !m.IsDeleted
                        && groupIds.Contains(m.GroupId)
                        && m.Status == GroupMembershipStatus.Active,
                    ct
                );
                var memberCounts = memberships
                    .GroupBy(m => m.GroupId)
                    .ToDictionary(g => g.Key, g => g.Count());

                foreach (var g in groups)
                {
                    offeringLookup.TryGetValue(g.OfferingId, out var off);
                    memberCounts.TryGetValue(g.Id, out var count);
                    var fillRate =
                        g.MaxCapacity > 0
                            ? Math.Round((decimal)count * 100m / g.MaxCapacity, 1)
                            : 0m;

                    sb.Append(Sanitize(_idEncryption.Encrypt(g.Id))).Append(',');
                    sb.Append(Sanitize(IsRestricted("nameEn") ? "[REDACTED]" : g.NameEn))
                        .Append(',');
                    sb.Append(Sanitize(IsRestricted("nameAr") ? "[REDACTED]" : g.NameAr))
                        .Append(',');
                    sb.Append(Sanitize(off?.NameEn ?? string.Empty)).Append(',');
                    sb.Append(
                            Sanitize(
                                off != null ? _idEncryption.Encrypt(off.BranchId) : string.Empty
                            )
                        )
                        .Append(',');
                    sb.Append(g.MinCapacity).Append(',');
                    sb.Append(g.MaxCapacity).Append(',');
                    sb.Append(count).Append(',');
                    sb.Append(fillRate.ToString("F1")).Append(',');
                    sb.Append(
                        Sanitize(IsRestricted("status") ? "[REDACTED]" : g.Status.ToString())
                    );
                    sb.AppendLine();
                    rowCount++;
                }
                break;
            }

            case "trials":
            {
                sb.AppendLine("TrialId,AthleteId,OfferingName,Status,CreatedAt");
                var trials = (
                    await _trialRepository.FindAsync(
                        t =>
                            t.TenantId == tenantId
                            && !t.IsDeleted
                            && offeringIds.Contains(t.OfferingId),
                        ct
                    )
                )
                    .Where(t =>
                        assignedAthleteIds == null || assignedAthleteIds.Contains(t.AthleteId)
                    )
                    .Take(1000)
                    .ToList();

                foreach (var t in trials)
                {
                    offeringLookup.TryGetValue(t.OfferingId, out var off);
                    sb.Append(Sanitize(_idEncryption.Encrypt(t.Id))).Append(',');
                    sb.Append(Sanitize(_idEncryption.Encrypt(t.AthleteId))).Append(',');
                    sb.Append(Sanitize(off?.NameEn ?? string.Empty)).Append(',');
                    sb.Append(Sanitize(IsRestricted("status") ? "[REDACTED]" : t.Status.ToString()))
                        .Append(',');
                    sb.Append(t.CreatedAt.ToString("yyyy-MM-dd HH:mm"));
                    sb.AppendLine();
                    rowCount++;
                }
                break;
            }

            case "enrollments":
            {
                sb.AppendLine(
                    "EnrollmentId,AthleteId,ProgramName,OfferingName,EnrollmentDate,EnrollmentStatus,BillingStatus,Currency,PriceAmount"
                );
                var enrollments = (
                    await _enrollmentRepository.FindAsync(
                        e =>
                            e.TenantId == tenantId
                            && !e.IsDeleted
                            && offeringIds.Contains(e.OfferingId),
                        ct
                    )
                )
                    .Where(e =>
                        assignedAthleteIds == null || assignedAthleteIds.Contains(e.AthleteId)
                    )
                    .Take(1000)
                    .ToList();

                foreach (var e in enrollments)
                {
                    offeringLookup.TryGetValue(e.OfferingId, out var off);
                    programs.TryGetValue(off?.ProgramId ?? Guid.Empty, out var prog);

                    sb.Append(Sanitize(_idEncryption.Encrypt(e.Id))).Append(',');
                    sb.Append(Sanitize(_idEncryption.Encrypt(e.AthleteId))).Append(',');
                    sb.Append(Sanitize(prog?.NameEn ?? string.Empty)).Append(',');
                    sb.Append(Sanitize(off?.NameEn ?? string.Empty)).Append(',');
                    sb.Append(e.EnrollmentDate.ToString("yyyy-MM-dd")).Append(',');
                    sb.Append(Sanitize(IsRestricted("status") ? "[REDACTED]" : e.Status.ToString()))
                        .Append(',');
                    sb.Append(
                            Sanitize(
                                IsRestricted("billingStatus")
                                    ? "[REDACTED]"
                                    : e.BillingStatus.ToString()
                            )
                        )
                        .Append(',');
                    sb.Append(
                            Sanitize(IsRestricted("priceCurrency") ? "[REDACTED]" : e.PriceCurrency)
                        )
                        .Append(',');
                    sb.Append(
                        IsRestricted("priceAmount") ? "[REDACTED]" : e.PriceAmount.ToString("F2")
                    );
                    sb.AppendLine();
                    rowCount++;
                }
                break;
            }
        }

        var csvBytes = Encoding.UTF8.GetBytes(sb.ToString());
        var fileName = $"academy_{normalizedDataset}_export_{DateTime.UtcNow:yyyyMMdd_HHmmss}.csv";

        return Result<ExportCsvResultDto>.Success(
            new ExportCsvResultDto(
                CsvBytes: csvBytes,
                ContentType: "text/csv; charset=utf-8",
                FileName: fileName,
                RowCount: rowCount
            )
        );
    }

    private static string Sanitize(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return "\"\"";
        var cleaned = CsvFormulaGuard.StripBidiControls(value);
        var neutralized = CsvFormulaGuard.Neutralize(cleaned);
        return $"\"{neutralized.Replace("\"", "\"\"")}\"";
    }
}
