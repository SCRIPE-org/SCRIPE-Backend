using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Domain.Entities;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Academy.Application.Queries;

public sealed record GetProgramOfferingsQuery(
    Guid? BranchId = null,
    Guid? SeasonId = null,
    Guid? ProgramId = null
) : IQuery<Result<IReadOnlyList<ProgramOfferingDto>>>, IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}

public sealed class GetProgramOfferingsQueryHandler
    : IRequestHandler<GetProgramOfferingsQuery, Result<IReadOnlyList<ProgramOfferingDto>>>
{
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver _scopeResolver;

    public GetProgramOfferingsQueryHandler(
        IAcademyRepository<ProgramOffering> offeringRepository,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver scopeResolver
    )
    {
        _offeringRepository = offeringRepository;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<IReadOnlyList<ProgramOfferingDto>>> Handle(
        GetProgramOfferingsQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.TenantId == null || _currentUser.TenantId == Guid.Empty)
        {
            return Result.Failure<IReadOnlyList<ProgramOfferingDto>>(
                Error.Unauthorized("A valid tenant context is required.")
            );
        }

        var tenantId = _currentUser.TenantId.Value;

        if (!_currentUser.IsSystemProtectedAdmin && _scopeResolver == null)
        {
            return Result.Failure<IReadOnlyList<ProgramOfferingDto>>(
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
                return Result.Failure<IReadOnlyList<ProgramOfferingDto>>(
                    Error.Forbidden(
                        "You do not have authorization to view offerings for this branch."
                    )
                );
            }
        }

        var offerings = await _offeringRepository.FindAsync(
            o => o.TenantId == tenantId && !o.IsDeleted,
            ct
        );
        var query = offerings.AsEnumerable();

        if (request.BranchId.HasValue)
        {
            query = query.Where(o => o.BranchId == request.BranchId.Value);
        }
        else if (!_currentUser.IsSystemProtectedAdmin && _scopeResolver != null)
        {
            var distinctBranches = offerings.Select(o => o.BranchId).Distinct().ToList();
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

            query = query.Where(o => accessibleBranches.Contains(o.BranchId));
        }

        if (request.SeasonId.HasValue)
        {
            query = query.Where(o => o.SeasonId == request.SeasonId.Value);
        }

        if (request.ProgramId.HasValue)
        {
            query = query.Where(o => o.ProgramId == request.ProgramId.Value);
        }

        IReadOnlyList<ProgramOfferingDto> dtos = query
            .OrderBy(o => o.NameEn)
            .Select(o => new ProgramOfferingDto(
                o.Id,
                o.ProgramId,
                o.BranchId,
                o.SeasonId,
                o.ExternalLocationId,
                o.NameEn,
                o.NameAr,
                o.StartDate,
                o.EndDate,
                o.MaxCapacity,
                o.MinCapacity,
                o.EnrolledCount,
                o.CatalogPriceDefinitionId,
                o.Status.ToString()
            ))
            .ToList();

        return Result<IReadOnlyList<ProgramOfferingDto>>.Success(dtos);
    }
}
