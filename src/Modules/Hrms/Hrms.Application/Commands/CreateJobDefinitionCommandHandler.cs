using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Hrms.Application.Abstractions;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

public sealed class CreateJobDefinitionCommandHandler
    : IRequestHandler<CreateJobDefinitionCommand, Result<string>>
{
    private readonly IJobDefinitionRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public CreateJobDefinitionCommandHandler(
        IJobDefinitionRepository repository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        ICurrentUser currentUser
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<string>> Handle(
        CreateJobDefinitionCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var code = request.Code.Trim();
        var existing = await _repository.GetByCodeAsync(code, tenantId.Value, ct);
        if (existing != null)
        {
            return Error.Validation(
                ErrorCodes.AlreadyExists,
                "A job position with this code already exists."
            );
        }

        var entity = new JobDefinition
        {
            TenantId = tenantId.Value,
            Code = code,
            Title = request.Title.Trim(),
            Description = request.Description?.Trim(),
            IsActive = request.IsActive,
        };

        await _repository.AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(entity.Id);
    }
}
