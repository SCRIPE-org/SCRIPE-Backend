using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Application.Services;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

public sealed record GetPublicHolidaysQuery(
    int Year,
    string? BranchId = null,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<IReadOnlyList<PublicHolidayResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetPublicHolidaysQueryHandler
    : IRequestHandler<GetPublicHolidaysQuery, Result<IReadOnlyList<PublicHolidayResponse>>>
{
    private readonly IPublicHolidayRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _ids;
    private readonly ICurrentUser? _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    public GetPublicHolidaysQueryHandler(
        IPublicHolidayRepository repository,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids,
        ICurrentUser? currentUser = null,
        IOperationalScopeAccessResolver? scopeResolver = null,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _ids = ids;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<IReadOnlyList<PublicHolidayResponse>>> Handle(
        GetPublicHolidaysQuery request,
        CancellationToken ct
    )
    {
        Guid? branchId = null;
        if (!string.IsNullOrWhiteSpace(request.BranchId))
        {
            branchId = _idEncryption.TryDecrypt(request.BranchId);
            if (!branchId.HasValue)
            {
                return Error.Validation("InvalidBranchId", "Invalid branch ID.");
            }

            if (
                !await HrmsBranchScopeHelper.CanAccessExplicitBranchAsync(
                    _scopeResolver,
                    _currentUser,
                    branchId.Value,
                    ct
                )
            )
            {
                return Error.Forbidden(
                    "Access to public holidays in this branch is not authorized."
                );
            }
        }

        var items = await _repository.GetByYearAsync(request.Year, branchId, ct);
        if (!branchId.HasValue)
        {
            var candidateBranches = items
                .Where(h => h.BranchId.HasValue && h.BranchId.Value != Guid.Empty)
                .Select(h => h.BranchId!.Value);
            var allowedBranches = await HrmsBranchScopeHelper.ResolveAccessibleBranchesAsync(
                _scopeResolver,
                _currentUser,
                candidateBranches,
                ct
            );
            if (allowedBranches is not null)
            {
                // National/company-wide holidays (BranchId == null) remain visible; branch-specific holidays are scoped.
                items = items
                    .Where(h => !h.BranchId.HasValue || allowedBranches.Contains(h.BranchId.Value))
                    .ToList();
            }
        }

        var restricted = _restrictedFieldsResolver is not null
            ? await _restrictedFieldsResolver.GetRestrictedFieldsAsync("public-holidays", ct)
            : null;
        var effectiveSortBy = SortCriteriaHelper.SuppressRestrictedSortBy(
            request.SortBy,
            restricted
        );
        var descending = SortCriteriaHelper.IsDescending(request.SortDirection);
        IOrderedEnumerable<Domain.Entities.PublicHoliday> ordered = effectiveSortBy switch
        {
            "date" => descending
                ? items.OrderByDescending(x => x.Date)
                : items.OrderBy(x => x.Date),
            "nameen" => descending
                ? items.OrderByDescending(x => x.NameEn, StringComparer.OrdinalIgnoreCase)
                : items.OrderBy(x => x.NameEn, StringComparer.OrdinalIgnoreCase),
            "namear" => descending
                ? items.OrderByDescending(x => x.NameAr, StringComparer.OrdinalIgnoreCase)
                : items.OrderBy(x => x.NameAr, StringComparer.OrdinalIgnoreCase),
            "isactive" => descending
                ? items.OrderByDescending(x => x.IsActive)
                : items.OrderBy(x => x.IsActive),
            "createdat" => descending
                ? items.OrderByDescending(x => x.CreatedAt)
                : items.OrderBy(x => x.CreatedAt),
            _ => items.OrderBy(x => x.Date),
        };

        var dtos = ordered.ThenBy(x => x.Id).Select(x => x.ToResponse(_ids)).ToList();
        return Result.Success<IReadOnlyList<PublicHolidayResponse>>(dtos);
    }
}
