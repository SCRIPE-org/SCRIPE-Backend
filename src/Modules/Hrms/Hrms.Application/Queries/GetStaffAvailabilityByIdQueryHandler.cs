using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Hrms.Application.DTOs;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

/// <summary>
/// Handler for GetStaffAvailabilityByIdQuery
/// </summary>
public sealed class GetStaffAvailabilityByIdQueryHandler
    : IRequestHandler<GetStaffAvailabilityByIdQuery, Result<StaffAvailabilityResponse>>
{
    private readonly IStaffAvailabilityRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;

    public GetStaffAvailabilityByIdQueryHandler(
        IStaffAvailabilityRepository repository,
        IIdEncryptionService idEncryption,
        IMapper mapper,
        ILocalizer localizer)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _l = localizer;
    }

    public async Task<Result<StaffAvailabilityResponse>> Handle(
        GetStaffAvailabilityByIdQuery request,
        CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("staffAvailability") }]);
        }

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("staffAvailability"));
        }

        return _mapper.Map<StaffAvailabilityResponse>(entity);
    }
}
