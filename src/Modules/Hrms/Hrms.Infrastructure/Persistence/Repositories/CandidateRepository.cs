using Core.Application.Common;
using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

/// <summary>
/// Repository implementation for recruitment candidates and related records.
/// </summary>
public class CandidateRepository : Repository<Candidate, Guid>, ICandidateRepository
{
    public CandidateRepository(HrmsDbContext context)
        : base(context) { }

    public async Task<string> GetNextCandidateCodeAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        var codes = await Context
            .Set<Candidate>()
            .IgnoreQueryFilters()
            .Where(c => c.TenantId == tenantId && !string.IsNullOrEmpty(c.CandidateCode))
            .Select(c => c.CandidateCode)
            .ToListAsync(ct);

        var existingCodes = new HashSet<string>(codes, StringComparer.OrdinalIgnoreCase);
        var maxNumber = 0;
        foreach (var code in codes)
        {
            if (code.StartsWith("CND-", StringComparison.OrdinalIgnoreCase))
            {
                var suffix = code[4..];
                if (suffix.Length == 6 && int.TryParse(suffix, out var num) && num > maxNumber)
                {
                    maxNumber = num;
                }
            }
        }

        var nextNum = maxNumber + 1;
        var candidate = $"CND-{nextNum:D6}";
        while (existingCodes.Contains(candidate))
        {
            nextNum++;
            candidate = $"CND-{nextNum:D6}";
        }

        return candidate;
    }

    public async Task<Candidate?> GetDetailedByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await Context
            .Set<Candidate>()
            .AsNoTracking()
            .Where(c => c.Id == id && !c.IsDeleted)
            .Include(c =>
                c.Interviews.Where(i => !i.IsDeleted)
                    .OrderBy(i => i.RoundNumber)
                    .ThenBy(i => i.CreatedAt)
            )
            .Include(c => c.Documents.Where(d => !d.IsDeleted).OrderByDescending(d => d.CreatedAt))
            .Include(c =>
                c.Activities.Where(a => !a.IsDeleted)
                    .OrderByDescending(a => a.OccurredAtUtc)
                    .ThenByDescending(a => a.CreatedAt)
            )
            .AsSplitQuery()
            .FirstOrDefaultAsync(ct);
    }

    public Task<(IReadOnlyList<Candidate> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        CandidateStatus? status = null,
        Guid? intendedBranchId = null,
        Guid? intendedDepartmentId = null,
        Guid? jobDefinitionId = null,
        string? source = null,
        CancellationToken ct = default
    ) =>
        GetPagedCoreAsync(
            page,
            pageSize,
            search,
            status,
            intendedBranchId,
            allowedIntendedBranchIds: null,
            intendedDepartmentId,
            jobDefinitionId,
            source,
            includeFullName: true,
            includeCandidateCode: true,
            includeEmail: true,
            includePhone: true,
            includeAppliedJobTitle: true,
            sortBy: null,
            sortDirection: null,
            ct
        );

    public Task<(IReadOnlyList<Candidate> Items, int TotalCount)> GetPagedFilteredAsync(
        int page,
        int pageSize,
        string? search,
        CandidateStatus? status,
        Guid? intendedBranchId,
        Guid? intendedDepartmentId,
        Guid? jobDefinitionId,
        string? source,
        bool includeFullName,
        bool includeCandidateCode,
        bool includeEmail,
        bool includePhone,
        bool includeAppliedJobTitle,
        CancellationToken ct = default
    ) =>
        GetPagedCoreAsync(
            page,
            pageSize,
            search,
            status,
            intendedBranchId,
            allowedIntendedBranchIds: null,
            intendedDepartmentId,
            jobDefinitionId,
            source,
            includeFullName,
            includeCandidateCode,
            includeEmail,
            includePhone,
            includeAppliedJobTitle,
            sortBy: null,
            sortDirection: null,
            ct
        );

    public Task<(IReadOnlyList<Candidate> Items, int TotalCount)> GetPagedSortedAsync(
        int page,
        int pageSize,
        string? search,
        CandidateStatus? status,
        Guid? intendedBranchId,
        IReadOnlyCollection<Guid>? allowedIntendedBranchIds,
        Guid? intendedDepartmentId,
        Guid? jobDefinitionId,
        string? source,
        bool includeFullName,
        bool includeCandidateCode,
        bool includeEmail,
        bool includePhone,
        bool includeAppliedJobTitle,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) =>
        GetPagedCoreAsync(
            page,
            pageSize,
            search,
            status,
            intendedBranchId,
            allowedIntendedBranchIds,
            intendedDepartmentId,
            jobDefinitionId,
            source,
            includeFullName,
            includeCandidateCode,
            includeEmail,
            includePhone,
            includeAppliedJobTitle,
            sortBy,
            sortDirection,
            ct
        );

    public async Task<IReadOnlyList<Guid>?> GetDistinctIntendedBranchIdsAsync(
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(new NotDeletedSpec<Candidate>())
            .Where(c => c.IntendedBranchId.HasValue && c.IntendedBranchId.Value != Guid.Empty)
            .Select(c => c.IntendedBranchId!.Value)
            .Distinct()
            .ToListAsync(ct);

    public Task<(IReadOnlyList<Candidate> Items, int TotalCount)> GetPagedByBranchesAsync(
        int page,
        int pageSize,
        string? search,
        CandidateStatus? status,
        IReadOnlyCollection<Guid> allowedIntendedBranchIds,
        Guid? intendedDepartmentId,
        Guid? jobDefinitionId,
        string? source,
        bool includeFullName,
        bool includeCandidateCode,
        bool includeEmail,
        bool includePhone,
        bool includeAppliedJobTitle,
        CancellationToken ct = default
    ) =>
        GetPagedCoreAsync(
            page,
            pageSize,
            search,
            status,
            intendedBranchId: null,
            allowedIntendedBranchIds,
            intendedDepartmentId,
            jobDefinitionId,
            source,
            includeFullName,
            includeCandidateCode,
            includeEmail,
            includePhone,
            includeAppliedJobTitle,
            sortBy: null,
            sortDirection: null,
            ct
        );

    private async Task<(IReadOnlyList<Candidate> Items, int TotalCount)> GetPagedCoreAsync(
        int page,
        int pageSize,
        string? search,
        CandidateStatus? status,
        Guid? intendedBranchId,
        IReadOnlyCollection<Guid>? allowedIntendedBranchIds,
        Guid? intendedDepartmentId,
        Guid? jobDefinitionId,
        string? source,
        bool includeFullName,
        bool includeCandidateCode,
        bool includeEmail,
        bool includePhone,
        bool includeAppliedJobTitle,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct
    )
    {
        if (page < 1)
            page = 1;
        if (pageSize < 1)
            pageSize = 1;
        if (pageSize > 100)
            pageSize = 100;

        var query = AsNoTracking().Where(new NotDeletedSpec<Candidate>());

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(c =>
                (includeFullName && c.FullName.ToLower().Contains(term))
                || (includeCandidateCode && c.CandidateCode.ToLower().Contains(term))
                || (includeEmail && c.Email != null && c.Email.ToLower().Contains(term))
                || (includePhone && c.Phone != null && c.Phone.ToLower().Contains(term))
                || (
                    includeAppliedJobTitle
                    && c.AppliedJobTitle != null
                    && c.AppliedJobTitle.ToLower().Contains(term)
                )
            );
        }

        if (status.HasValue)
        {
            query = query.Where(c => c.Status == status.Value);
        }

        if (intendedBranchId.HasValue)
        {
            query = query.Where(c => c.IntendedBranchId == intendedBranchId.Value);
        }
        else if (allowedIntendedBranchIds is not null)
        {
            if (allowedIntendedBranchIds.Count == 0)
            {
                return (Array.Empty<Candidate>(), 0);
            }

            query = query.Where(c =>
                c.IntendedBranchId.HasValue
                && allowedIntendedBranchIds.Contains(c.IntendedBranchId.Value)
            );
        }

        if (intendedDepartmentId.HasValue)
        {
            query = query.Where(c => c.IntendedDepartmentId == intendedDepartmentId.Value);
        }

        if (jobDefinitionId.HasValue)
        {
            query = query.Where(c => c.JobDefinitionId == jobDefinitionId.Value);
        }

        if (!string.IsNullOrWhiteSpace(source))
        {
            var sourceTerm = source.Trim().ToLower();
            query = query.Where(c => c.Source != null && c.Source.ToLower() == sourceTerm);
        }

        var totalCount = await query.CountAsync(ct);
        var offset = ((long)page - 1) * pageSize;
        if (offset >= totalCount)
        {
            return (Array.Empty<Candidate>(), totalCount);
        }

        var descending = SortCriteriaHelper.IsDescending(sortDirection);
        IOrderedQueryable<Candidate> ordered = SortCriteriaHelper.NormalizeKey(sortBy) switch
        {
            "candidatecode" => descending
                ? query.OrderByDescending(c => c.CandidateCode)
                : query.OrderBy(c => c.CandidateCode),
            "fullname" => descending
                ? query.OrderByDescending(c => c.FullName)
                : query.OrderBy(c => c.FullName),
            "appliedjobtitle" => descending
                ? query.OrderByDescending(c => c.AppliedJobTitle)
                : query.OrderBy(c => c.AppliedJobTitle),
            "applicationdate" => descending
                ? query.OrderByDescending(c => c.ApplicationDate)
                : query.OrderBy(c => c.ApplicationDate),
            "status" => descending
                ? query.OrderByDescending(c => c.Status)
                : query.OrderBy(c => c.Status),
            "source" => descending
                ? query.OrderByDescending(c => c.Source)
                : query.OrderBy(c => c.Source),
            "createdat" => descending
                ? query.OrderByDescending(c => c.CreatedAt)
                : query.OrderBy(c => c.CreatedAt),
            _ => query.OrderByDescending(c => c.CreatedAt),
        };

        var items = await ordered
            .ThenBy(c => c.Id)
            .Skip((int)offset)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<bool> TryMarkConvertedAsync(
        Guid candidateId,
        Guid tenantId,
        Guid staffMemberId,
        Guid? convertedByUserId,
        DateTime convertedAtUtc,
        CancellationToken ct = default
    )
    {
        var newRowVersion = Guid.NewGuid().ToByteArray();
        var affected = await Context
            .Set<Candidate>()
            .IgnoreQueryFilters()
            .Where(c =>
                c.Id == candidateId
                && c.TenantId == tenantId
                && !c.IsDeleted
                && c.Status == CandidateStatus.Accepted
                && c.ConvertedStaffMemberId == null
            )
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(c => c.ConvertedStaffMemberId, staffMemberId)
                        .SetProperty(c => c.ConvertedByUserId, convertedByUserId)
                        .SetProperty(c => c.ConvertedAt, convertedAtUtc)
                        .SetProperty(c => c.ModifiedAt, convertedAtUtc)
                        .SetProperty(c => c.ModifiedBy, convertedByUserId)
                        .SetProperty(c => c.RowVersion, newRowVersion),
                ct
            );

        return affected == 1;
    }

    public async Task AddInterviewAsync(
        CandidateInterview interview,
        CancellationToken ct = default
    )
    {
        await Context.Set<CandidateInterview>().AddAsync(interview, ct);
    }

    public Task<CandidateInterview?> GetInterviewByIdAsync(
        Guid interviewId,
        CancellationToken ct = default
    )
    {
        return Context
            .Set<CandidateInterview>()
            .Where(i => !i.IsDeleted && i.Id == interviewId)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<IReadOnlyList<CandidateInterview>> GetInterviewsByCandidateIdAsync(
        Guid candidateId,
        CancellationToken ct = default
    )
    {
        return await Context
            .Set<CandidateInterview>()
            .AsNoTracking()
            .Where(i => !i.IsDeleted && i.CandidateId == candidateId)
            .OrderBy(i => i.RoundNumber)
            .ThenBy(i => i.CreatedAt)
            .ToListAsync(ct);
    }

    public async Task AddDocumentAsync(CandidateDocument document, CancellationToken ct = default)
    {
        await Context.Set<CandidateDocument>().AddAsync(document, ct);
    }

    public Task<CandidateDocument?> GetDocumentByIdAsync(
        Guid documentId,
        CancellationToken ct = default
    )
    {
        return Context
            .Set<CandidateDocument>()
            .Where(d => !d.IsDeleted && d.Id == documentId)
            .FirstOrDefaultAsync(ct);
    }

    public void DeleteDocument(CandidateDocument document)
    {
        Context.Set<CandidateDocument>().Remove(document);
    }

    public async Task AddActivityAsync(CandidateActivity activity, CancellationToken ct = default)
    {
        await Context.Set<CandidateActivity>().AddAsync(activity, ct);
    }
}
