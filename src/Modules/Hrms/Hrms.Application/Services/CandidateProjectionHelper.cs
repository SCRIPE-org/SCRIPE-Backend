using Core.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Services;

/// <summary>
/// Shared projection helpers for mapping recruitment aggregates to API response DTOs
/// with cross-module Branch/Department and HRMS JobDefinition/JobGrade/EmployeeCode enrichment.
/// </summary>
internal static class CandidateProjectionHelper
{
    public static async Task<IReadOnlyList<CandidateListResponse>> BuildListResponsesAsync(
        IReadOnlyList<Candidate> items,
        IIdEncryptionService idEncryption,
        IBranchReader? branchReader,
        IDepartmentReader? departmentReader,
        IJobDefinitionRepository? jobDefinitionRepository,
        IJobGradeRepository? jobGradeRepository,
        IStaffMemberRepository? staffMemberRepository,
        CancellationToken ct
    )
    {
        if (items.Count == 0)
        {
            return Array.Empty<CandidateListResponse>();
        }

        var branchNames = new Dictionary<Guid, string>();
        if (branchReader != null)
        {
            var branchRefs = items
                .Where(x => x.IntendedBranchId.HasValue && x.TenantId.HasValue)
                .Select(x => (TenantId: x.TenantId!.Value, BranchId: x.IntendedBranchId!.Value))
                .Distinct()
                .ToList();

            foreach (var (tenantId, branchId) in branchRefs)
            {
                var res = await branchReader.GetByIdAsync(tenantId, branchId, ct);
                if (res.IsSuccess && !string.IsNullOrWhiteSpace(res.Value.Name))
                {
                    branchNames[branchId] = res.Value.Name;
                }
            }
        }

        var deptDetails = new Dictionary<Guid, DepartmentSummary>();
        if (departmentReader != null)
        {
            var deptRefs = items
                .Where(x => x.IntendedDepartmentId.HasValue && x.TenantId.HasValue)
                .Select(x => (TenantId: x.TenantId!.Value, DeptId: x.IntendedDepartmentId!.Value))
                .Distinct()
                .ToList();

            foreach (var (tenantId, deptId) in deptRefs)
            {
                var res = await departmentReader.GetByIdAsync(tenantId, deptId, ct);
                if (res.IsSuccess && res.Value != null)
                {
                    deptDetails[deptId] = res.Value;
                }
            }
        }

        var jobTitles = new Dictionary<Guid, string>();
        if (jobDefinitionRepository != null)
        {
            foreach (
                var jobDefId in items
                    .Where(x => x.JobDefinitionId.HasValue)
                    .Select(x => x.JobDefinitionId!.Value)
                    .Distinct()
            )
            {
                var def = await jobDefinitionRepository.GetByIdAsync(jobDefId, ct);
                if (def != null && !string.IsNullOrWhiteSpace(def.Title))
                {
                    jobTitles[jobDefId] = def.Title;
                }
            }
        }

        var gradeLabels = new Dictionary<Guid, string>();
        if (jobGradeRepository != null)
        {
            foreach (
                var gradeId in items
                    .Where(x => x.JobGradeId.HasValue)
                    .Select(x => x.JobGradeId!.Value)
                    .Distinct()
            )
            {
                var grade = await jobGradeRepository.GetByIdAsync(gradeId, ct);
                if (grade != null && !string.IsNullOrWhiteSpace(grade.Label))
                {
                    gradeLabels[gradeId] = grade.Label;
                }
            }
        }

        var employeeCodes = new Dictionary<Guid, string>();
        if (staffMemberRepository != null)
        {
            var staffIds = items
                .Where(x => x.ConvertedStaffMemberId.HasValue)
                .Select(x => x.ConvertedStaffMemberId!.Value)
                .Distinct()
                .ToList();

            if (staffIds.Count > 0)
            {
                var staffRows = await staffMemberRepository.GetByIdsAsync(staffIds, ct);
                foreach (var s in staffRows)
                {
                    if (!string.IsNullOrWhiteSpace(s.EmployeeCode))
                    {
                        employeeCodes[s.Id] = s.EmployeeCode;
                    }
                }
            }
        }

        return items
            .Select(entity =>
            {
                string? branchName =
                    entity.IntendedBranchId.HasValue
                    && branchNames.TryGetValue(entity.IntendedBranchId.Value, out var bn)
                        ? bn
                        : null;
                DepartmentSummary? dept =
                    entity.IntendedDepartmentId.HasValue
                    && deptDetails.TryGetValue(entity.IntendedDepartmentId.Value, out var d)
                        ? d
                        : null;
                var deptName =
                    dept != null
                        ? (!string.IsNullOrWhiteSpace(dept.NameEn) ? dept.NameEn : dept.Name)
                        : null;
                string? jobDefTitle =
                    entity.JobDefinitionId.HasValue
                    && jobTitles.TryGetValue(entity.JobDefinitionId.Value, out var jt)
                        ? jt
                        : null;
                string? gradeLabel =
                    entity.JobGradeId.HasValue
                    && gradeLabels.TryGetValue(entity.JobGradeId.Value, out var gl)
                        ? gl
                        : null;
                string? empCode =
                    entity.ConvertedStaffMemberId.HasValue
                    && employeeCodes.TryGetValue(entity.ConvertedStaffMemberId.Value, out var ec)
                        ? ec
                        : null;

                return new CandidateListResponse(
                    Id: idEncryption.Encrypt(entity.Id),
                    CandidateCode: entity.CandidateCode,
                    FullName: entity.FullName,
                    Email: entity.Email,
                    Phone: entity.Phone,
                    JobDefinitionId: entity.JobDefinitionId.HasValue
                        ? idEncryption.Encrypt(entity.JobDefinitionId.Value)
                        : null,
                    JobDefinitionTitle: jobDefTitle,
                    AppliedJobTitle: entity.AppliedJobTitle,
                    JobGradeId: entity.JobGradeId.HasValue
                        ? idEncryption.Encrypt(entity.JobGradeId.Value)
                        : null,
                    JobGradeLabel: gradeLabel,
                    IntendedBranchId: entity.IntendedBranchId.HasValue
                        ? idEncryption.Encrypt(entity.IntendedBranchId.Value)
                        : null,
                    IntendedBranchName: branchName,
                    IntendedDepartmentId: entity.IntendedDepartmentId.HasValue
                        ? idEncryption.Encrypt(entity.IntendedDepartmentId.Value)
                        : null,
                    IntendedDepartmentName: deptName,
                    IntendedDepartmentNameEn: dept?.NameEn,
                    IntendedDepartmentNameAr: dept?.NameAr,
                    ApplicationDate: entity.ApplicationDate,
                    Source: entity.Source,
                    Status: entity.Status,
                    DecisionReason: entity.DecisionReason,
                    ConvertedStaffMemberId: entity.ConvertedStaffMemberId.HasValue
                        ? idEncryption.Encrypt(entity.ConvertedStaffMemberId.Value)
                        : null,
                    ConvertedEmployeeCode: empCode,
                    ConvertedAt: entity.ConvertedAt,
                    CreatedAt: entity.CreatedAt,
                    ModifiedAt: entity.ModifiedAt,
                    Notes: entity.Notes
                );
            })
            .ToList();
    }

    public static async Task<CandidateResponse> BuildDetailResponseAsync(
        Candidate entity,
        IIdEncryptionService idEncryption,
        IBranchReader? branchReader,
        IDepartmentReader? departmentReader,
        IJobDefinitionRepository? jobDefinitionRepository,
        IJobGradeRepository? jobGradeRepository,
        IStaffMemberRepository? staffMemberRepository,
        CancellationToken ct,
        bool includeInterviews = true
    )
    {
        string? branchName = null;
        if (entity.IntendedBranchId.HasValue && entity.TenantId.HasValue && branchReader != null)
        {
            var res = await branchReader.GetByIdAsync(
                entity.TenantId.Value,
                entity.IntendedBranchId.Value,
                ct
            );
            if (res.IsSuccess && !string.IsNullOrWhiteSpace(res.Value.Name))
            {
                branchName = res.Value.Name;
            }
        }

        string? deptName = null;
        string? deptNameEn = null;
        string? deptNameAr = null;
        if (
            entity.IntendedDepartmentId.HasValue
            && entity.TenantId.HasValue
            && departmentReader != null
        )
        {
            var res = await departmentReader.GetByIdAsync(
                entity.TenantId.Value,
                entity.IntendedDepartmentId.Value,
                ct
            );
            if (res.IsSuccess && res.Value != null)
            {
                deptNameEn = res.Value.NameEn;
                deptNameAr = res.Value.NameAr;
                deptName = !string.IsNullOrWhiteSpace(res.Value.NameEn)
                    ? res.Value.NameEn
                    : res.Value.Name;
            }
        }

        string? jobDefTitle = null;
        if (entity.JobDefinitionId.HasValue && jobDefinitionRepository != null)
        {
            var def = await jobDefinitionRepository.GetByIdAsync(entity.JobDefinitionId.Value, ct);
            if (def != null && !string.IsNullOrWhiteSpace(def.Title))
            {
                jobDefTitle = def.Title;
            }
        }

        string? gradeLabel = null;
        if (entity.JobGradeId.HasValue && jobGradeRepository != null)
        {
            var grade = await jobGradeRepository.GetByIdAsync(entity.JobGradeId.Value, ct);
            if (grade != null && !string.IsNullOrWhiteSpace(grade.Label))
            {
                gradeLabel = grade.Label;
            }
        }

        string? convertedEmployeeCode = null;
        if (entity.ConvertedStaffMemberId.HasValue && staffMemberRepository != null)
        {
            var staff = await staffMemberRepository.GetByIdAsync(
                entity.ConvertedStaffMemberId.Value,
                ct
            );
            if (staff != null && !string.IsNullOrWhiteSpace(staff.EmployeeCode))
            {
                convertedEmployeeCode = staff.EmployeeCode;
            }
        }

        var rescheduleReasonByRound = entity
            .Activities.Where(a =>
                !a.IsDeleted
                && string.Equals(
                    a.ActivityType,
                    "InterviewRescheduled",
                    StringComparison.OrdinalIgnoreCase
                )
                && !string.IsNullOrWhiteSpace(a.Details)
            )
            .OrderByDescending(a => a.OccurredAtUtc)
            .ThenByDescending(a => a.CreatedAt)
            .Select(a => new
            {
                Round = TryExtractRoundNumber(a.Summary),
                Reason = a.Details!.Trim(),
            })
            .Where(x => x.Round.HasValue)
            .GroupBy(x => x.Round!.Value)
            .ToDictionary(g => g.Key, g => g.First().Reason);

        var interviews = includeInterviews
            ? entity
                .Interviews.Where(i => !i.IsDeleted)
                .OrderBy(i => i.RoundNumber)
                .ThenBy(i => i.CreatedAt)
                .Select(i =>
                    ToInterviewResponse(
                        i,
                        idEncryption,
                        !string.IsNullOrWhiteSpace(i.RescheduleReason) ? i.RescheduleReason
                            : rescheduleReasonByRound.TryGetValue(
                                i.RoundNumber,
                                out var fallbackReason
                            )
                                ? fallbackReason
                            : null
                    )
                )
                .ToList()
            : new List<CandidateInterviewResponse>();

        var documents = entity
            .Documents.Where(d => !d.IsDeleted)
            .OrderByDescending(d => d.CreatedAt)
            .Select(d => ToDocumentResponse(d, idEncryption))
            .ToList();

        var history = entity
            .Activities.Where(a => !a.IsDeleted)
            .OrderByDescending(a => a.OccurredAtUtc)
            .ThenByDescending(a => a.CreatedAt)
            .Select(a => ToActivityResponse(a, idEncryption))
            .ToList();

        return new CandidateResponse(
            Id: idEncryption.Encrypt(entity.Id),
            CandidateCode: entity.CandidateCode,
            FullName: entity.FullName,
            Email: entity.Email,
            Phone: entity.Phone,
            JobDefinitionId: entity.JobDefinitionId.HasValue
                ? idEncryption.Encrypt(entity.JobDefinitionId.Value)
                : null,
            JobDefinitionTitle: jobDefTitle,
            AppliedJobTitle: entity.AppliedJobTitle,
            JobGradeId: entity.JobGradeId.HasValue
                ? idEncryption.Encrypt(entity.JobGradeId.Value)
                : null,
            JobGradeLabel: gradeLabel,
            IntendedBranchId: entity.IntendedBranchId.HasValue
                ? idEncryption.Encrypt(entity.IntendedBranchId.Value)
                : null,
            IntendedBranchName: branchName,
            IntendedDepartmentId: entity.IntendedDepartmentId.HasValue
                ? idEncryption.Encrypt(entity.IntendedDepartmentId.Value)
                : null,
            IntendedDepartmentName: deptName,
            IntendedDepartmentNameEn: deptNameEn,
            IntendedDepartmentNameAr: deptNameAr,
            ApplicationDate: entity.ApplicationDate,
            Source: entity.Source,
            Status: entity.Status,
            DecisionReason: entity.DecisionReason,
            Notes: entity.Notes,
            ConvertedStaffMemberId: entity.ConvertedStaffMemberId.HasValue
                ? idEncryption.Encrypt(entity.ConvertedStaffMemberId.Value)
                : null,
            ConvertedEmployeeCode: convertedEmployeeCode,
            ConvertedAt: entity.ConvertedAt,
            ConvertedByUserId: entity.ConvertedByUserId.HasValue
                ? idEncryption.Encrypt(entity.ConvertedByUserId.Value)
                : null,
            RowVersion: entity.RowVersion,
            CreatedAt: entity.CreatedAt,
            ModifiedAt: entity.ModifiedAt,
            Interviews: interviews,
            Documents: documents,
            History: history
        );
    }

    public static CandidateInterviewResponse ToInterviewResponse(
        CandidateInterview interview,
        IIdEncryptionService idEncryption,
        string? fallbackRescheduleReason = null
    ) =>
        new(
            Id: idEncryption.Encrypt(interview.Id),
            CandidateId: idEncryption.Encrypt(interview.CandidateId),
            RoundNumber: interview.RoundNumber,
            InterviewType: interview.InterviewType,
            ScheduledStartUtc: interview.ScheduledStartUtc,
            ScheduledEndUtc: interview.ScheduledEndUtc,
            InterviewerStaffMemberId: interview.InterviewerStaffMemberId.HasValue
                ? idEncryption.Encrypt(interview.InterviewerStaffMemberId.Value)
                : null,
            InterviewerName: interview.InterviewerName,
            LocationOrLink: interview.LocationOrLink,
            Status: interview.Status,
            Score: interview.Score,
            Recommendation: interview.Recommendation,
            Notes: interview.Notes,
            EvaluationSummary: interview.EvaluationSummary,
            RescheduledFromUtc: interview.RescheduledFromUtc,
            CancellationReason: interview.CancellationReason,
            CreatedAt: interview.CreatedAt,
            RescheduleReason: !string.IsNullOrWhiteSpace(interview.RescheduleReason)
                ? interview.RescheduleReason
                : fallbackRescheduleReason
        );

    public static CandidateDocumentResponse ToDocumentResponse(
        CandidateDocument document,
        IIdEncryptionService idEncryption
    ) =>
        new(
            Id: idEncryption.Encrypt(document.Id),
            CandidateId: idEncryption.Encrypt(document.CandidateId),
            DocumentType: document.DocumentType,
            Title: document.Title,
            DocumentMediaId: document.DocumentMediaId,
            FileName: document.FileName,
            FileSize: document.FileSize,
            MimeType: document.MimeType,
            Notes: document.Notes,
            CreatedAt: document.CreatedAt
        );

    public static CandidateActivityResponse ToActivityResponse(
        CandidateActivity activity,
        IIdEncryptionService idEncryption
    ) =>
        new(
            Id: idEncryption.Encrypt(activity.Id),
            CandidateId: idEncryption.Encrypt(activity.CandidateId),
            ActivityType: activity.ActivityType,
            PreviousStatus: activity.PreviousStatus,
            NewStatus: activity.NewStatus,
            Summary: activity.Summary,
            Details: activity.Details,
            PerformedByUserId: activity.PerformedByUserId.HasValue
                ? idEncryption.Encrypt(activity.PerformedByUserId.Value)
                : null,
            PerformedByName: activity.PerformedByName,
            OccurredAtUtc: activity.OccurredAtUtc,
            Metadata: BuildActivityMetadata(activity)
        );

    private static int? TryExtractRoundNumber(string? summary)
    {
        if (
            string.IsNullOrWhiteSpace(summary)
            || !summary.StartsWith("Round ", StringComparison.OrdinalIgnoreCase)
        )
        {
            return null;
        }
        var rest = summary[6..];
        var spaceIdx = rest.IndexOf(' ');
        if (spaceIdx <= 0)
            return null;
        return int.TryParse(rest[..spaceIdx], out var round) ? round : null;
    }

    private static IReadOnlyDictionary<string, string?>? BuildActivityMetadata(
        CandidateActivity activity
    )
    {
        var meta = new Dictionary<string, string?>(StringComparer.Ordinal);
        if (activity.PreviousStatus.HasValue)
        {
            meta["previousStatus"] = activity.PreviousStatus.Value.ToString();
        }
        if (activity.NewStatus.HasValue)
        {
            meta["newStatus"] = activity.NewStatus.Value.ToString();
        }
        var round = TryExtractRoundNumber(activity.Summary);
        if (round.HasValue)
        {
            meta["round"] = round.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        if (!string.IsNullOrWhiteSpace(activity.Details))
        {
            meta["details"] = activity.Details;
        }
        return meta.Count > 0 ? meta : null;
    }
}
