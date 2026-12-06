using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Command handler for <see cref="RevokeAccountDelegationCommand"/>.
/// </summary>
public sealed class RevokeAccountDelegationCommandHandler
    : IRequestHandler<RevokeAccountDelegationCommand, Result>
{
    private readonly ICurrentUser _currentUser;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IAuditService _auditService;
    private readonly ILocalizer _l;
    private readonly IAdminPermissionCache? _permissionCache;

    /// <summary>
    /// Initializes a new instance of <see cref="RevokeAccountDelegationCommandHandler"/>.
    /// </summary>
    public RevokeAccountDelegationCommandHandler(
        ICurrentUser currentUser,
        ISovereignAccountRepository sovereignRepository,
        IIdentityUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        IAuditService auditService,
        ILocalizer localizer,
        IAdminPermissionCache? permissionCache = null
    )
    {
        _currentUser = currentUser;
        _sovereignRepository = sovereignRepository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _auditService = auditService;
        _l = localizer;
        _permissionCache = permissionCache;
    }

    /// <summary>
    /// Revokes an active authority delegation created by the current administrator.
    /// </summary>
    public async Task<Result> Handle(RevokeAccountDelegationCommand request, CancellationToken ct)
    {
        if (_currentUser.Id is not Guid adminId)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);

        if (_idEncryption.TryDecrypt(request.EncryptedDelegationId) is not Guid delegationId)
            return Error.Validation(ErrorCodes.ValidationFailed, "Invalid delegation ID.");

        var callerTenantId =
            _currentUser.ClaimTenantId
            ?? (_currentUser.ContextTenantId.HasValue ? null : _currentUser.TenantId);
        var delegations = await _sovereignRepository.GetDelegationsAsync(
            adminId,
            callerTenantId,
            ct
        );
        var delegateAdminId = delegations
            ?.FirstOrDefault(d => d.Id == delegationId && d.PrincipalAdminId == adminId)
            ?.DelegateAdminId;

        var revoked = await _sovereignRepository.RevokeDelegationAsync(adminId, delegationId, ct);
        if (!revoked)
            return Error.NotFound(ErrorCodes.NotFound, "Delegation not found.");

        await _unitOfWork.SaveChangesAsync(ct);
        if (delegateAdminId.HasValue)
            _permissionCache?.InvalidateAdmin(delegateAdminId.Value);

        await _auditService.LogSecurityEventAsync(
            "Account.DelegationRevoked",
            JsonSerializer.Serialize(new { AdminId = adminId, DelegationId = delegationId }),
            ct
        );

        return Result.Success();
    }
}
