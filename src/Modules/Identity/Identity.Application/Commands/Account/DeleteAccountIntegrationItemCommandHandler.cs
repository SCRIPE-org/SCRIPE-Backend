using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Command handler for <see cref="DeleteAccountIntegrationItemCommand"/>.
/// Revokes a Personal Access Token (PAT) owned by the current administrator.
/// </summary>
public sealed class DeleteAccountIntegrationItemCommandHandler
    : IRequestHandler<DeleteAccountIntegrationItemCommand, Result>
{
    private readonly ICurrentUser _currentUser;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IAuditService _auditService;
    private readonly ILocalizer _l;
    private readonly IQuotaCounterService? _quotaCounterService;

    /// <summary>
    /// Initializes a new instance of <see cref="DeleteAccountIntegrationItemCommandHandler"/>.
    /// </summary>
    public DeleteAccountIntegrationItemCommandHandler(
        ICurrentUser currentUser,
        ISovereignAccountRepository sovereignRepository,
        IIdentityUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        IAuditService auditService,
        ILocalizer localizer,
        IQuotaCounterService? quotaCounterService = null
    )
    {
        _currentUser = currentUser;
        _sovereignRepository = sovereignRepository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _auditService = auditService;
        _l = localizer;
        _quotaCounterService = quotaCounterService;
    }

    /// <summary>
    /// Revokes an integration item owned by the current administrator.
    /// </summary>
    public async Task<Result> Handle(
        DeleteAccountIntegrationItemCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is not Guid adminId)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);

        if (!string.Equals(request.ItemType, "PAT", StringComparison.OrdinalIgnoreCase))
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Only Personal Access Tokens (PAT) can be revoked through this endpoint."
            );
        }

        if (_idEncryption.TryDecrypt(request.EncryptedItemId) is not Guid id || id == Guid.Empty)
            return Error.Validation(ErrorCodes.ValidationFailed, "Invalid integration item ID.");

        var existing = await _sovereignRepository.GetPersonalAccessTokenByIdAsync(id, ct);
        if (existing is null || existing.AdminId != adminId || existing.TenantId != _currentUser.TenantId)
            return Error.NotFound(ErrorCodes.NotFound, "Personal Access Token not found.");

        var removed = await _sovereignRepository.RevokePersonalAccessTokenAsync(adminId, id, ct);
        if (!removed)
            return Error.NotFound(ErrorCodes.NotFound, "Personal Access Token not found.");

        await _unitOfWork.SaveChangesAsync(ct);

        if (existing.TenantId is Guid tid && tid != Guid.Empty && _quotaCounterService is not null)
        {
            await _quotaCounterService.DecrementUsedAsync(
                tid,
                QuotaResourceTypes.ApiKey,
                ct
            );
        }

        await _auditService.LogSecurityEventAsync(
            "Account.PersonalAccessTokenRevoked",
            JsonSerializer.Serialize(new { AdminId = adminId, PatId = id }),
            ct
        );

        return Result.Success();
    }
}
