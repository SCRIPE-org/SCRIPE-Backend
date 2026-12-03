using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

public sealed class GetJobDefinitionByIdQueryHandler
    : IRequestHandler<GetJobDefinitionByIdQuery, Result<JobDefinitionResponse>>
{
    private readonly IJobDefinitionRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _ids;

    public GetJobDefinitionByIdQueryHandler(
        IJobDefinitionRepository repository,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _ids = ids;
    }

    public async Task<Result<JobDefinitionResponse>> Handle(
        GetJobDefinitionByIdQuery request,
        CancellationToken ct
    )
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid Job Position ID.");
        }

        var entity = await _repository.GetByIdAsync(decrypted.Value, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Job Position not found.");
        }

        return entity.ToResponse(_ids);
    }
}
