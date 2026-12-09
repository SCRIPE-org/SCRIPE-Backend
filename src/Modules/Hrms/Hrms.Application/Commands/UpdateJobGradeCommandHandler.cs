using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Hrms.Application.Abstractions;
using Hrms.Application.Services;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

public sealed class UpdateJobGradeCommandHandler : IRequestHandler<UpdateJobGradeCommand, Result>
{
    private readonly IJobGradeRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public UpdateJobGradeCommandHandler(
        IJobGradeRepository repository,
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

    public async Task<Result> Handle(UpdateJobGradeCommand request, CancellationToken ct)
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid Job Grade ID.");
        }

        var entity = await _repository.GetByIdAsync(decrypted.Value, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Job Grade not found.");
        }

        var tenantError = HrmsBranchScopeHelper.VerifyTenantOwnership(
            _currentUser,
            entity.TenantId
        );
        if (tenantError is not null)
        {
            return tenantError;
        }

        var tenantId = HrmsBranchScopeHelper.ResolveEffectiveTenantId(
            _currentUser,
            entity.TenantId
        );
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var scopeError = await HrmsBranchScopeHelper.EnsureTenantWideScopeAsync(
            _scopeResolver,
            _currentUser,
            ct,
            tenantId.Value
        );
        if (scopeError is not null)
        {
            return scopeError;
        }

        var code = request.Code.Trim();
        if (!string.Equals(entity.Code, code, StringComparison.OrdinalIgnoreCase))
        {
            var existing = await _repository.GetByCodeAsync(code, tenantId.Value, ct);
            if (existing != null && existing.Id != entity.Id)
            {
                return Error.Validation(
                    ErrorCodes.AlreadyExists,
                    "A job grade with this code already exists."
                );
            }
        }

        entity.Code = code;
        entity.Label = request.Label.Trim();
        entity.Description = request.Description?.Trim();
        entity.SortOrder = request.SortOrder;
        entity.IsActive = request.IsActive;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
