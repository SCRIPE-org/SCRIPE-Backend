using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

/// <summary>
/// Handler for GetQualificationByIdQuery
/// </summary>
public sealed class GetQualificationByIdQueryHandler
    : IRequestHandler<GetQualificationByIdQuery, Result<QualificationResponse>>
{
    private readonly IQualificationRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _ids;
    private readonly ILocalizer _l;

    public GetQualificationByIdQueryHandler(
        IQualificationRepository repository,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids,
        ILocalizer localizer
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _ids = ids;
        _l = localizer;
    }

    public async Task<Result<QualificationResponse>> Handle(
        GetQualificationByIdQuery request,
        CancellationToken ct
    )
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("qualification") }]
            );
        }
        var id = decrypted.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("qualification"));
        }

        return entity.ToResponse(_ids);
    }
}
