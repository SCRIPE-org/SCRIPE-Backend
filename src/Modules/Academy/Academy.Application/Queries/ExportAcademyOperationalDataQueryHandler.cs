using System.Text;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Academy.Application.Abstractions;
using Academy.Application.Security;
using Academy.Domain.Entities;
using Academy.Domain.Enums;

namespace Academy.Application.Queries;

/// <summary>
/// Handler for Governed Operational CSV exports (A8).
/// Enforces:
/// 1. Strict tenant and branch scoping.
/// 2. Safeguarding and field masking for minors (no guardian phone numbers, personal emails, or medical notes).
/// 3. CSV injection prevention (escaping formula-leading =, +, -, @, tab, cr).
/// 4. UTF-8 BOM encoding for Excel Arabic rendering.
/// 5. Bounded row limit (max 1000) to protect server memory.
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

    public ExportAcademyOperationalDataQueryHandler(
        IAcademyRepository<AcademyEnrollment> enrollmentRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        IAcademyRepository<AcademyProgram> programRepository,
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyRepository<TrainingGroup> groupRepository,
        IAcademyRepository<GroupMembership> membershipRepository,
        IAcademyRepository<AcademyTrial> trialRepository,
        ICurrentUser currentUser)
    {
        _enrollmentRepository = enrollmentRepository;
        _offeringRepository = offeringRepository;
        _programRepository = programRepository;
        _athleteRepository = athleteRepository;
        _groupRepository = groupRepository;
        _membershipRepository = membershipRepository;
        _trialRepository = trialRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<ExportCsvResultDto>> Handle(ExportAcademyOperationalDataQuery request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure<ExportCsvResultDto>(Error.Unauthorized("A valid tenant context is required."));
        }

        var tenantId = _currentUser.TenantId.Value;

        // 1. Branch authorization check
        if (request.BranchId.HasValue && request.BranchId.Value != Guid.Empty)
        {
            if (!MultiBranchScopeEvaluator.CanAccessBranch(_currentUser, tenantId, request.BranchId.Value))
            {
                return Result.Failure<ExportCsvResultDto>(Error.Forbidden("Access to export data for this branch is not authorized."));
            }
        }

        // 2. Discover accessible offerings
        var allOfferings = await _offeringRepository.FindAsync(o => o.TenantId == tenantId, ct);
        var accessibleOfferings = allOfferings
            .Where(o => MultiBranchScopeEvaluator.CanAccessBranch(_currentUser, tenantId, o.BranchId))
            .ToList();

        if (request.BranchId.HasValue && request.BranchId.Value != Guid.Empty)
        {
            accessibleOfferings = accessibleOfferings.Where(o => o.BranchId == request.BranchId.Value).ToList();
        }

        if (request.ProgramId.HasValue && request.ProgramId.Value != Guid.Empty)
        {
            accessibleOfferings = accessibleOfferings.Where(o => o.ProgramId == request.ProgramId.Value).ToList();
        }

        if (request.SeasonId.HasValue && request.SeasonId.Value != Guid.Empty)
        {
            accessibleOfferings = accessibleOfferings.Where(o => o.SeasonId == request.SeasonId.Value).ToList();
        }

        var offeringIds = accessibleOfferings.Select(o => o.Id).ToHashSet();
        var offeringLookup = accessibleOfferings.ToDictionary(o => o.Id);

        var programIds = accessibleOfferings.Select(o => o.ProgramId).Distinct().ToHashSet();
        var programs = (await _programRepository.FindAsync(p => p.TenantId == tenantId && programIds.Contains(p.Id), ct))
            .ToDictionary(p => p.Id);

        var sb = new StringBuilder();
        sb.Append('\uFEFF'); // UTF-8 BOM
        var normalizedDataset = request.Dataset?.Trim().ToLowerInvariant() ?? "enrollments";
        int rowCount = 0;

        switch (normalizedDataset)
        {
            case "athletes":
            {
                sb.AppendLine("AthleteId,FirstNameEn,LastNameEn,FirstNameAr,LastNameAr,Gender,YearOfBirth,MedicalClearance,Status");
                var enrollments = await _enrollmentRepository.FindAsync(e => e.TenantId == tenantId && offeringIds.Contains(e.OfferingId), ct);
                var athleteIds = enrollments.Select(e => e.AthleteId).Distinct().Take(1000).ToHashSet();
                var athletes = await _athleteRepository.FindAsync(a => a.TenantId == tenantId && athleteIds.Contains(a.Id), ct);

                foreach (var a in athletes.Take(1000))
                {
                    // Strict Youth Safeguarding: NO guardian phone numbers, email addresses, or raw medical history in export
                    sb.Append(Sanitize(a.Id.ToString())).Append(',');
                    sb.Append(Sanitize(a.FirstNameEn)).Append(',');
                    sb.Append(Sanitize(a.LastNameEn)).Append(',');
                    sb.Append(Sanitize(a.FirstNameAr)).Append(',');
                    sb.Append(Sanitize(a.LastNameAr)).Append(',');
                    sb.Append(Sanitize(a.Gender)).Append(',');
                    sb.Append(a.DateOfBirth.Year.ToString()).Append(',');
                    sb.Append(Sanitize(a.MedicalClearanceSigned ? "Signed" : "Pending")).Append(',');
                    sb.Append(Sanitize(a.Status));
                    sb.AppendLine();
                    rowCount++;
                }
                break;
            }

            case "groups":
            {
                sb.AppendLine("GroupId,GroupNameEn,GroupNameAr,OfferingName,BranchId,MinCapacity,MaxCapacity,ActiveMembers,FillRatePercent,Status");
                var groups = (await _groupRepository.FindAsync(g => g.TenantId == tenantId && offeringIds.Contains(g.OfferingId), ct))
                    .Take(1000)
                    .ToList();
                var groupIds = groups.Select(g => g.Id).ToHashSet();
                var memberships = await _membershipRepository.FindAsync(
                    m => m.TenantId == tenantId && groupIds.Contains(m.GroupId) && m.Status == GroupMembershipStatus.Active, ct);
                var memberCounts = memberships.GroupBy(m => m.GroupId).ToDictionary(g => g.Key, g => g.Count());

                foreach (var g in groups)
                {
                    offeringLookup.TryGetValue(g.OfferingId, out var off);
                    memberCounts.TryGetValue(g.Id, out var count);
                    var fillRate = g.MaxCapacity > 0 ? Math.Round((decimal)count * 100m / g.MaxCapacity, 1) : 0m;

                    sb.Append(Sanitize(g.Id.ToString())).Append(',');
                    sb.Append(Sanitize(g.NameEn)).Append(',');
                    sb.Append(Sanitize(g.NameAr)).Append(',');
                    sb.Append(Sanitize(off?.NameEn ?? string.Empty)).Append(',');
                    sb.Append(Sanitize(off?.BranchId.ToString() ?? string.Empty)).Append(',');
                    sb.Append(g.MinCapacity).Append(',');
                    sb.Append(g.MaxCapacity).Append(',');
                    sb.Append(count).Append(',');
                    sb.Append(fillRate.ToString("F1")).Append(',');
                    sb.Append(Sanitize(g.Status.ToString()));
                    sb.AppendLine();
                    rowCount++;
                }
                break;
            }

            case "trials":
            {
                sb.AppendLine("TrialId,AthleteId,OfferingName,Status,CreatedAt");
                var trials = (await _trialRepository.FindAsync(t => t.TenantId == tenantId && offeringIds.Contains(t.OfferingId), ct))
                    .Take(1000)
                    .ToList();

                foreach (var t in trials)
                {
                    offeringLookup.TryGetValue(t.OfferingId, out var off);
                    sb.Append(Sanitize(t.Id.ToString())).Append(',');
                    sb.Append(Sanitize(t.AthleteId.ToString())).Append(',');
                    sb.Append(Sanitize(off?.NameEn ?? string.Empty)).Append(',');
                    sb.Append(Sanitize(t.Status.ToString())).Append(',');
                    sb.Append(t.CreatedAt.ToString("yyyy-MM-dd HH:mm"));
                    sb.AppendLine();
                    rowCount++;
                }
                break;
            }

            case "enrollments":
            default:
            {
                sb.AppendLine("EnrollmentId,AthleteId,ProgramName,OfferingName,EnrollmentDate,EnrollmentStatus,BillingStatus,Currency,PriceAmount");
                var enrollments = (await _enrollmentRepository.FindAsync(e => e.TenantId == tenantId && offeringIds.Contains(e.OfferingId), ct))
                    .Take(1000)
                    .ToList();

                foreach (var e in enrollments)
                {
                    offeringLookup.TryGetValue(e.OfferingId, out var off);
                    programs.TryGetValue(off?.ProgramId ?? Guid.Empty, out var prog);

                    sb.Append(Sanitize(e.Id.ToString())).Append(',');
                    sb.Append(Sanitize(e.AthleteId.ToString())).Append(',');
                    sb.Append(Sanitize(prog?.NameEn ?? string.Empty)).Append(',');
                    sb.Append(Sanitize(off?.NameEn ?? string.Empty)).Append(',');
                    sb.Append(e.EnrollmentDate.ToString("yyyy-MM-dd")).Append(',');
                    sb.Append(Sanitize(e.Status.ToString())).Append(',');
                    sb.Append(Sanitize(e.BillingStatus.ToString())).Append(',');
                    sb.Append(Sanitize(e.PriceCurrency)).Append(',');
                    sb.Append(e.PriceAmount.ToString("F2"));
                    sb.AppendLine();
                    rowCount++;
                }
                break;
            }
        }

        var csvBytes = Encoding.UTF8.GetBytes(sb.ToString());
        var fileName = $"academy_{normalizedDataset}_export_{DateTime.UtcNow:yyyyMMdd_HHmmss}.csv";

        return Result<ExportCsvResultDto>.Success(new ExportCsvResultDto(
            CsvBytes: csvBytes,
            ContentType: "text/csv; charset=utf-8",
            FileName: fileName,
            RowCount: rowCount
        ));
    }

    private static string Sanitize(string? value)
    {
        if (string.IsNullOrEmpty(value)) return "\"\"";
        var sanitized = value;
        if (sanitized.StartsWith('=') || sanitized.StartsWith('+') ||
            sanitized.StartsWith('-') || sanitized.StartsWith('@') ||
            sanitized.StartsWith('\t') || sanitized.StartsWith('\r'))
        {
            sanitized = "'" + sanitized;
        }
        sanitized = sanitized.Replace("\"", "\"\"");
        return $"\"{sanitized}\"";
    }
}
