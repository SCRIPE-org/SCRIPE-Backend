using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

public sealed class GetWorkScheduleByIdQueryHandler
    : IRequestHandler<GetWorkScheduleByIdQuery, Result<WorkScheduleResponse>>
{
    private readonly IWorkScheduleRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _ids;

    public GetWorkScheduleByIdQueryHandler(
        IWorkScheduleRepository repository,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _ids = ids;
    }

    public async Task<Result<WorkScheduleResponse>> Handle(
        GetWorkScheduleByIdQuery request,
        CancellationToken ct
    )
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid Work Schedule ID.");
        }

        var entity = await _repository.GetByIdWithDaysAsync(decrypted.Value, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Work Schedule not found.");
        }

        return entity.ToResponse(_ids);
    }
}
