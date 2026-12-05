using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Hrms.Application.Abstractions;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

public sealed class DeleteJobDefinitionCommandHandler
    : IRequestHandler<DeleteJobDefinitionCommand, Result>
{
    private readonly IJobDefinitionRepository _repository;
    private readonly IStaffMemberRepository _staffRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;

    public DeleteJobDefinitionCommandHandler(
        IJobDefinitionRepository repository,
        IStaffMemberRepository staffRepository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork
    )
    {
        _repository = repository;
        _staffRepository = staffRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(DeleteJobDefinitionCommand request, CancellationToken ct)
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

        var isReferenced = await _staffRepository.IsJobDefinitionReferencedAsync(entity.Id, ct);
        if (isReferenced)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Cannot delete job position because it is currently assigned to one or more employees."
            );
        }

        _repository.Delete(entity);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
