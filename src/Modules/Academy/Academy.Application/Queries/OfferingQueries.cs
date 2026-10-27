using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Application.Security;
using Academy.Domain.Entities;

namespace Academy.Application.Queries;

public sealed record GetProgramOfferingsQuery(
    Guid? BranchId = null,
    Guid? SeasonId = null,
    Guid? ProgramId = null
) : IRequest<Result<IReadOnlyList<ProgramOfferingDto>>>;

public sealed class GetProgramOfferingsQueryHandler : IRequestHandler<GetProgramOfferingsQuery, Result<IReadOnlyList<ProgramOfferingDto>>>
{
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly ICurrentUser _currentUser;

    public GetProgramOfferingsQueryHandler(
        IAcademyRepository<ProgramOffering> offeringRepository,
        ICurrentUser currentUser)
    {
        _offeringRepository = offeringRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<IReadOnlyList<ProgramOfferingDto>>> Handle(GetProgramOfferingsQuery request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure<IReadOnlyList<ProgramOfferingDto>>(Error.Unauthorized("A valid tenant context is required."));
        }

        var tenantId = _currentUser.TenantId.Value;

        // If explicit branch requested, evaluate branch access
        if (request.BranchId.HasValue && !MultiBranchScopeEvaluator.CanAccessBranch(_currentUser, tenantId, request.BranchId.Value))
        {
            return Result.Failure<IReadOnlyList<ProgramOfferingDto>>(Error.Forbidden("You do not have authorization to view offerings for this branch."));
        }

        var offerings = await _offeringRepository.GetAllAsync(ct);
        var query = offerings.AsEnumerable();

        if (request.BranchId.HasValue)
        {
            query = query.Where(o => o.BranchId == request.BranchId.Value);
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
