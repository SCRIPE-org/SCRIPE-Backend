using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Application.Services;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

/// <summary>
/// Handler for GetStaffAssignmentsQuery
/// </summary>
public sealed class GetStaffAssignmentsQueryHandler
    : IRequestHandler<GetStaffAssignmentsQuery, Result<PagedResult<StaffAssignmentListResponse>>>
{
    private readonly IStaffAssignmentRepository _repository;
    private readonly SecureIdMapper _ids;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;
    private readonly IStaffMemberRepository? _staffRepository;
    private readonly IIdEncryptionService? _idEncryption;
    private readonly ICurrentUser? _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public GetStaffAssignmentsQueryHandler(
        IStaffAssignmentRepository repository,
        SecureIdMapper ids,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null,
        IStaffMemberRepository? staffRepository = null,
        IIdEncryptionService? idEncryption = null,
        ICurrentUser? currentUser = null,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _repository = repository;
        _ids = ids;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _staffRepository = staffRepository;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<PagedResult<StaffAssignmentListResponse>>> Handle(
        GetStaffAssignmentsQuery request,
        CancellationToken ct
    )
    {
        var restricted = _restrictedFieldsResolver is not null
            ? await _restrictedFieldsResolver.GetRestrictedFieldsAsync("staff-assignments", ct)
            : null;

        if (
            !string.IsNullOrWhiteSpace(request.Search)
            && restricted is not null
            && restricted.Contains("AssignmentType", StringComparer.OrdinalIgnoreCase)
        )
        {
            return EmptyPage(request.Page, request.PageSize);
        }

        var effectiveSortBy = request.SortBy;
        var effectiveSortDirection = request.SortDirection;
        if (
            !string.IsNullOrWhiteSpace(request.SortBy)
            && restricted is not null
            && restricted.Contains(request.SortBy.Trim(), StringComparer.OrdinalIgnoreCase)
        )
        {
            effectiveSortBy = null;
            effectiveSortDirection = null;
        }

        if (_currentUser is null || _scopeResolver is null)
        {
            return EmptyPage(request.Page, request.PageSize);
        }

        if (!_currentUser.TenantId.HasValue && !_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Tenant context is required.");
        }

        if (await HrmsBranchScopeHelper.HasTenantWideScopeAsync(_scopeResolver, _currentUser, ct))
        {
            var (allItems, allTotalCount) = await _repository.GetPagedAsync(
                request.Page,
                request.PageSize,
                request.Search,
                effectiveSortBy,
                effectiveSortDirection,
                ct
            );

            return new PagedResult<StaffAssignmentListResponse>(
                allItems.Select(item => item.ToListResponse(_ids)).ToList(),
                allTotalCount,
                request.Page,
                request.PageSize
            );
        }

        if (_staffRepository is null)
        {
            return EmptyPage(request.Page, request.PageSize);
        }

        var (shortCircuitEmpty, allowedBranchIds, _) =
            await HrmsBranchScopeHelper.ResolveListBranchFilterAsync(
                _scopeResolver,
                _currentUser,
                _staffRepository.GetDistinctHomeBranchIdsAsync,
                ct
            );

        if (shortCircuitEmpty)
        {
            return EmptyPage(request.Page, request.PageSize);
        }

        var ordered = await _repository.GetOrderedAsync(
            request.Search,
            effectiveSortBy,
            effectiveSortDirection,
            ct
        );
        if (ordered.Count == 0)
        {
            return EmptyPage(request.Page, request.PageSize);
        }

        var resolvedIds = ordered
            .Select(a => TryResolveStaffGuid(a.StaffMemberId))
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();

        if (resolvedIds.Count == 0)
        {
            return EmptyPage(request.Page, request.PageSize);
        }

        var staffRows = await _staffRepository.GetByIdsAsync(resolvedIds, ct);
        var allowedStaffIds = await ResolveAuthorizedStaffIdsAsync(staffRows, allowedBranchIds, ct);
        var scopedItems = ordered
            .Where(a =>
                TryResolveStaffGuid(a.StaffMemberId) is { } sid && allowedStaffIds.Contains(sid)
            )
            .ToList();

        var page = Math.Max(1, request.Page);
        var pageSize = Math.Max(1, request.PageSize);
        var paged = scopedItems.Skip((page - 1) * pageSize).Take(pageSize).ToList();

        return new PagedResult<StaffAssignmentListResponse>(
            paged.Select(item => item.ToListResponse(_ids)).ToList(),
            scopedItems.Count,
            request.Page,
            request.PageSize
        );
    }

    private async Task<HashSet<Guid>> ResolveAuthorizedStaffIdsAsync(
        IReadOnlyList<Domain.Entities.StaffMember> staffRows,
        IReadOnlyCollection<Guid>? allowedBranchIds,
        CancellationToken ct
    )
    {
        if (allowedBranchIds is not null)
        {
            var branchSet = allowedBranchIds.ToHashSet();
            return staffRows
                .Where(s =>
                    !s.IsDeleted
                    && s.HomeBranchId.HasValue
                    && branchSet.Contains(s.HomeBranchId.Value)
                )
                .Select(s => s.Id)
                .ToHashSet();
        }

        var candidateBranches = staffRows
            .Where(s => !s.IsDeleted && s.HomeBranchId.HasValue)
            .Select(s => s.HomeBranchId!.Value);
        var resolved = await HrmsBranchScopeHelper.ResolveAccessibleBranchesAsync(
            _scopeResolver,
            _currentUser,
            candidateBranches,
            ct
        );
        if (resolved is null)
        {
            return staffRows.Where(s => !s.IsDeleted).Select(s => s.Id).ToHashSet();
        }

        return staffRows
            .Where(s =>
                !s.IsDeleted && s.HomeBranchId.HasValue && resolved.Contains(s.HomeBranchId.Value)
            )
            .Select(s => s.Id)
            .ToHashSet();
    }

    private Guid? TryResolveStaffGuid(string? rawOrEncrypted)
    {
        if (string.IsNullOrWhiteSpace(rawOrEncrypted))
        {
            return null;
        }

        var decrypted = _idEncryption?.TryDecrypt(rawOrEncrypted);
        if (decrypted.HasValue && decrypted.Value != Guid.Empty)
        {
            return decrypted.Value;
        }

        return Guid.TryParse(rawOrEncrypted.Trim(), out var parsed) && parsed != Guid.Empty
            ? parsed
            : null;
    }

    private static PagedResult<StaffAssignmentListResponse> EmptyPage(int page, int pageSize) =>
        new(Array.Empty<StaffAssignmentListResponse>(), 0, page, pageSize);
}
