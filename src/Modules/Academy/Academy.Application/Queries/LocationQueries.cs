using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Domain.Entities;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Academy.Application.Queries;

public sealed record GetExternalLocationsQuery(Guid? BranchId = null)
    : IQuery<Result<IReadOnlyList<ExternalLocationDto>>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}

public sealed class GetExternalLocationsQueryHandler
    : IRequestHandler<GetExternalLocationsQuery, Result<IReadOnlyList<ExternalLocationDto>>>
{
    private readonly IAcademyRepository<ExternalLocation> _locationRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver _scopeResolver;

    public GetExternalLocationsQueryHandler(
        IAcademyRepository<ExternalLocation> locationRepository,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver scopeResolver
    )
    {
        _locationRepository = locationRepository;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<IReadOnlyList<ExternalLocationDto>>> Handle(
        GetExternalLocationsQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.TenantId == null || _currentUser.TenantId == Guid.Empty)
        {
            return Result.Failure<IReadOnlyList<ExternalLocationDto>>(
                Error.Unauthorized("A valid tenant context is required.")
            );
        }

        var tenantId = _currentUser.TenantId.Value;

        if (!_currentUser.IsSystemProtectedAdmin && _scopeResolver == null)
        {
            return Result.Failure<IReadOnlyList<ExternalLocationDto>>(
                Error.Forbidden("Operational branch scope access resolver is required.")
            );
        }

        if (request.BranchId.HasValue && !_currentUser.IsSystemProtectedAdmin)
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
                return Result.Failure<IReadOnlyList<ExternalLocationDto>>(
                    Error.Forbidden("Access to locations in this branch is not authorized.")
                );
            }
        }

        var locations = await _locationRepository.FindAsync(
            l => l.TenantId == tenantId && !l.IsDeleted,
            ct
        );
        var query = locations.AsEnumerable();

        if (request.BranchId.HasValue)
        {
            query = query.Where(l => l.BranchId == request.BranchId.Value || l.BranchId == null);
        }
        else if (!_currentUser.IsSystemProtectedAdmin && _scopeResolver != null)
        {
            var distinctBranches = locations
                .Where(l => l.BranchId.HasValue)
                .Select(l => l.BranchId!.Value)
                .Distinct()
                .ToList();

            var accessibleBranches =
                distinctBranches.Count == 0
                    ? new HashSet<Guid>()
                    : (
                        await _scopeResolver.GetAccessibleBranchIdsAsync(
                            tenantId,
                            distinctBranches,
                            "branches.scope-override",
                            ct
                        )
                    ).ToHashSet();

            query = query.Where(l =>
                !l.BranchId.HasValue || accessibleBranches.Contains(l.BranchId.Value)
            );
        }

        IReadOnlyList<ExternalLocationDto> dtos = query
            .OrderBy(l => l.NameEn)
            .Select(l => new ExternalLocationDto(
                l.Id,
                l.BranchId,
                l.NameEn,
                l.NameAr,
                l.Address,
                l.ContactName,
                l.ContactPhone,
                l.Notes,
                l.AvailabilityDisclaimer,
                l.IsActive
            ))
            .ToList();

        return Result<IReadOnlyList<ExternalLocationDto>>.Success(dtos);
    }
}
