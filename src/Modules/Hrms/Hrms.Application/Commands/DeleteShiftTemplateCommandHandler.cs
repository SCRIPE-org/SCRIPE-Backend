using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Hrms.Application.Abstractions;
using Hrms.Application.Services;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

public sealed class DeleteShiftTemplateCommandHandler
    : IRequestHandler<DeleteShiftTemplateCommand, Result>
{
    private readonly IShiftTemplateRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public DeleteShiftTemplateCommandHandler(
        IShiftTemplateRepository repository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result> Handle(DeleteShiftTemplateCommand request, CancellationToken ct)
    {
        var tenantResult = HrmsBranchScopeHelper.RequireTenantContext(_currentUser);
        if (tenantResult.IsFailure)
        {
            return tenantResult.Error;
        }
        var tenantId = tenantResult.Value;

        var shiftId = _idEncryption.TryDecrypt(request.Id);
        if (!shiftId.HasValue || shiftId.Value == Guid.Empty)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Shift template not found.");
        }

        var template = await _repository.GetByIdAsync(shiftId.Value, ct);
        if (template == null || template.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Shift template not found.");
        }

        var scopeError = await HrmsBranchScopeHelper.EnsureTenantWideScopeAsync(
            _scopeResolver,
            _currentUser,
            ct,
            tenantId
        );
        if (scopeError is not null)
        {
            return scopeError;
        }

        _repository.Delete(template);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
