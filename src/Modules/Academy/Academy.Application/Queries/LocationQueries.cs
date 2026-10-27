using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Domain.Entities;

namespace Academy.Application.Queries;

public sealed record GetExternalLocationsQuery(
    Guid? BranchId = null
) : IRequest<Result<IReadOnlyList<ExternalLocationDto>>>;

public sealed class GetExternalLocationsQueryHandler : IRequestHandler<GetExternalLocationsQuery, Result<IReadOnlyList<ExternalLocationDto>>>
{
    private readonly IAcademyRepository<ExternalLocation> _locationRepository;
    private readonly ICurrentUser _currentUser;

    public GetExternalLocationsQueryHandler(
        IAcademyRepository<ExternalLocation> locationRepository,
        ICurrentUser currentUser)
    {
        _locationRepository = locationRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<IReadOnlyList<ExternalLocationDto>>> Handle(GetExternalLocationsQuery request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure<IReadOnlyList<ExternalLocationDto>>(Error.Unauthorized("A valid tenant context is required."));
        }

        var locations = await _locationRepository.GetAllAsync(ct);
        var query = locations.AsEnumerable();

        if (request.BranchId.HasValue)
        {
            query = query.Where(l => l.BranchId == request.BranchId.Value || l.BranchId == null);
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
