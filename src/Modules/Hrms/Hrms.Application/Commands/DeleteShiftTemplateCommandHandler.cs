using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Hrms.Application.Abstractions;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

public sealed class DeleteShiftTemplateCommandHandler
    : IRequestHandler<DeleteShiftTemplateCommand, Result>
{
    private readonly IShiftTemplateRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public DeleteShiftTemplateCommandHandler(
        IShiftTemplateRepository repository,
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

    public async Task<Result> Handle(DeleteShiftTemplateCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var shiftId = _idEncryption.TryDecrypt(request.Id);
        if (!shiftId.HasValue || shiftId.Value == Guid.Empty)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Shift template not found.");
        }

        var template = await _repository.GetByIdAsync(shiftId.Value, ct);
        if (template == null || template.TenantId != tenantId.Value)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Shift template not found.");
        }

        _repository.Delete(template);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
