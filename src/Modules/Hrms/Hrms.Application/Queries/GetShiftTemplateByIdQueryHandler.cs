using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

public sealed class GetShiftTemplateByIdQueryHandler
    : IRequestHandler<GetShiftTemplateByIdQuery, Result<ShiftTemplateResponse>>
{
    private readonly IShiftTemplateRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _ids;

    public GetShiftTemplateByIdQueryHandler(
        IShiftTemplateRepository repository,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _ids = ids;
    }

    public async Task<Result<ShiftTemplateResponse>> Handle(
        GetShiftTemplateByIdQuery request,
        CancellationToken ct
    )
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid Shift Template ID.");
        }

        var entity = await _repository.GetByIdAsync(decrypted.Value, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Shift Template not found.");
        }

        return entity.ToResponse(_ids);
    }
}
