using Core.Domain.Abstractions;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;

namespace Hrms.Domain.Interfaces;

/// <summary>
/// Repository interface for recruitment candidates and their interviews, documents, and activities.
/// </summary>
public interface ICandidateRepository : IRepository<Candidate, Guid>
{
    /// <summary>
    /// Generates the next sequential candidate code for the specified tenant (e.g., CND-000001).
    /// </summary>
    Task<string> GetNextCandidateCodeAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>
    /// Retrieves a candidate with non-deleted interviews, documents, and activity timeline.
    /// </summary>
    Task<Candidate?> GetDetailedByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Retrieves a paginated list of candidates with optional search and attribute filters.
    /// </summary>
    Task<(IReadOnlyList<Candidate> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        CandidateStatus? status = null,
        Guid? intendedBranchId = null,
        Guid? intendedDepartmentId = null,
        Guid? jobDefinitionId = null,
        string? source = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// FLS-filtered overload excluding restricted search columns.
    /// </summary>
    Task<(IReadOnlyList<Candidate> Items, int TotalCount)> GetPagedFilteredAsync(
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
    );

    Task<IReadOnlyList<Guid>?> GetDistinctIntendedBranchIdsAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Guid>?>(null);

    Task<(IReadOnlyList<Candidate> Items, int TotalCount)> GetPagedByBranchesAsync(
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
        GetPagedFilteredAsync(
            page,
            pageSize,
            search,
            status,
            null,
            intendedDepartmentId,
            jobDefinitionId,
            source,
            includeFullName,
            includeCandidateCode,
            includeEmail,
            includePhone,
            includeAppliedJobTitle,
            ct
        );

    Task<(IReadOnlyList<Candidate> Items, int TotalCount)> GetPagedSortedAsync(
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
        allowedIntendedBranchIds is not null
            ? GetPagedByBranchesAsync(
                page,
                pageSize,
                search,
                status,
                allowedIntendedBranchIds,
                intendedDepartmentId,
                jobDefinitionId,
                source,
                includeFullName,
                includeCandidateCode,
                includeEmail,
                includePhone,
                includeAppliedJobTitle,
                ct
            )
        : (
            !string.IsNullOrWhiteSpace(search)
            && (
                !includeFullName
                || !includeCandidateCode
                || !includeEmail
                || !includePhone
                || !includeAppliedJobTitle
            )
        )
            ? GetPagedFilteredAsync(
                page,
                pageSize,
                search,
                status,
                intendedBranchId,
                intendedDepartmentId,
                jobDefinitionId,
                source,
                includeFullName,
                includeCandidateCode,
                includeEmail,
                includePhone,
                includeAppliedJobTitle,
                ct
            )
        : GetPagedAsync(
            page,
            pageSize,
            search,
            status,
            intendedBranchId,
            intendedDepartmentId,
            jobDefinitionId,
            source,
            ct
        );

    /// <summary>
    /// Atomically marks an Accepted, unconverted candidate as converted to the given staff member.
    /// Returns false if the candidate was already converted or is not eligible.
    /// </summary>
    Task<bool> TryMarkConvertedAsync(
        Guid candidateId,
        Guid tenantId,
        Guid staffMemberId,
        Guid? convertedByUserId,
        DateTime convertedAtUtc,
        CancellationToken ct = default
    );

    Task AddInterviewAsync(CandidateInterview interview, CancellationToken ct = default);

    Task<CandidateInterview?> GetInterviewByIdAsync(
        Guid interviewId,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<CandidateInterview>> GetInterviewsByCandidateIdAsync(
        Guid candidateId,
        CancellationToken ct = default
    );

    Task AddDocumentAsync(CandidateDocument document, CancellationToken ct = default);

    Task<CandidateDocument?> GetDocumentByIdAsync(Guid documentId, CancellationToken ct = default);

    void DeleteDocument(CandidateDocument document);

    Task AddActivityAsync(CandidateActivity activity, CancellationToken ct = default);
}
