using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Commands;

/// <summary>
/// Handler for revoking a tenant's encryption key to immediately block decrypt operations.
/// </summary>
public sealed class RevokeTenantEncryptionKeyCommandHandler
    : IRequestHandler<RevokeTenantEncryptionKeyCommand, Result<bool>>
{
    private readonly ITenantEncryptionKeyRepository _keyRepo;
    private readonly ITenantInfoResolver _tenantResolver;
    private readonly ICurrentUser _currentUser;
    private readonly ICustomFieldsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public RevokeTenantEncryptionKeyCommandHandler(
        ITenantEncryptionKeyRepository keyRepo,
        ITenantInfoResolver tenantResolver,
        ICurrentUser currentUser,
        ICustomFieldsUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _keyRepo = keyRepo;
        _tenantResolver = tenantResolver;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result<bool>> Handle(
        RevokeTenantEncryptionKeyCommand request,
        CancellationToken ct
    )
    {
        TenantBasicInfo? tenant = null;

        if (!string.IsNullOrWhiteSpace(request.TenantCode))
        {
            tenant = await _tenantResolver.GetByCodeAsync(request.TenantCode, ct);
        }
        else if (_currentUser.EffectiveTenantId.HasValue)
        {
            tenant = await _tenantResolver.GetByIdAsync(_currentUser.EffectiveTenantId.Value, ct);
        }

        if (tenant is null)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["customFields.tenantNotFound", "Tenant not found."]
            );
        }

        if (
            _currentUser.EffectiveTenantId.HasValue
            && _currentUser.EffectiveTenantId.Value != tenant.Id
            && !_currentUser.IsSuperAdmin
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                _l["customFields.cannotManageOtherTenantKey", "Access denied."]
            );
        }

        var key = await _keyRepo.GetByTenantIdAsync(tenant.Id, ct);
        if (key is null)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["customFields.keyNotFound", "Tenant encryption key not found."]
            );
        }

        key.Status = EncryptionKeyStatus.Revoked;
        key.LastRotatedAt = DateTime.UtcNow;
        key.LastRotatedBy = _currentUser.Username ?? "System";

        _keyRepo.Update(key);
        await _unitOfWork.SaveChangesAsync(ct);

        return true;
    }
}
