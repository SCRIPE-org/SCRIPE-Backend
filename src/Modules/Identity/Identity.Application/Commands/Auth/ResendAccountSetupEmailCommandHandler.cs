using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.Abstractions;
using Core.Domain.RowLevelSecurity;
using Identity.Application.Services;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Resends the account setup email to a tenant user.
/// Validates hierarchy permissions, enforces cooldowns &amp; rate limits, and dispatches fresh credentials setup.
/// </summary>
public sealed class ResendAccountSetupEmailCommandHandler
    : IRequestHandler<ResendAccountSetupEmailCommand, Result>
{
    private readonly IUserRepository _userRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ITenantHierarchyService _tenantHierarchyService;
    private readonly IAccountSetupService _accountSetupService;
    private readonly ILogger<ResendAccountSetupEmailCommandHandler> _logger;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>
    /// Initializes a new instance of the <see cref="ResendAccountSetupEmailCommandHandler"/> class.
    /// </summary>
    public ResendAccountSetupEmailCommandHandler(
        IUserRepository userRepository,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ITenantHierarchyService tenantHierarchyService,
        IAccountSetupService accountSetupService,
        ILogger<ResendAccountSetupEmailCommandHandler> logger,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _userRepository = userRepository;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _tenantHierarchyService = tenantHierarchyService;
        _accountSetupService = accountSetupService;
        _logger = logger;
        _rlsElevation = rlsElevation;
    }

    /// <summary>
    /// Handles the resend account setup email operation.
    /// </summary>
    public async Task<Result> Handle(ResendAccountSetupEmailCommand request, CancellationToken ct)
    {
        // === 1. DECRYPT AND VALIDATE USER ID ===
        if (string.IsNullOrWhiteSpace(request.UserId))
        {
            return Result.Failure(
                Error.Validation(ErrorCodes.ValidationFailed, "User ID is required")
            );
        }

        var decryptedUserId = _idEncryption.TryDecrypt(request.UserId);
        if (decryptedUserId is null)
        {
            return Result.Failure(Error.Validation(ErrorCodes.ValidationFailed, "Invalid user ID"));
        }
        var userId = decryptedUserId.Value;

        // === 2. LOAD USER WITH TENANT (scoped lookup so hierarchy check can validate target tenant) ===
        Identity.Domain.Entities.User? user;
        using (
            var lookupScope = _rlsElevation?.Begin(
                RlsElevationReason.IdentityResolution,
                "ResendAccountSetupEmailCommandHandler.LoadTargetUser"
            )
        )
        {
            user = await _userRepository.GetByIdForAccountSetupAsync(userId, ct);
        }
        if (user == null)
        {
            return Result.Failure(Error.NotFound(ErrorCodes.NotFound, "User not found"));
        }

        // === 3. HIERARCHY & AUTHORIZATION SCOPE CHECK ===
        // Platform users (TenantId == null) can manage any user across all tenants.
        // Tenant users can only manage users belonging to their own tenant or descendant sub-tenants.
        if (_currentUser.TenantId.HasValue)
        {
            if (!user.TenantId.HasValue)
            {
                return Result.Failure(
                    Error.Forbidden(
                        ErrorCodes.Forbidden,
                        "Tenant operators cannot resend setup for platform operators."
                    )
                );
            }

            var isAllowed = await _tenantHierarchyService.IsDescendantOrSameAsync(
                _currentUser.TenantId.Value,
                user.TenantId.Value,
                ct
            );

            if (!isAllowed)
            {
                _logger.LogWarning(
                    "Security: Tenant {CallerTenantId} attempted unauthorized resend for user {TargetUserId} in tenant {TargetTenantId}",
                    _currentUser.TenantId.Value,
                    user.Id,
                    user.TenantId.Value
                );

                return Result.Failure(
                    Error.Forbidden(
                        ErrorCodes.Forbidden,
                        "You do not have permission to manage operators for this tenant."
                    )
                );
            }
        }

        // === 4. DELEGATE RESEND (enforcing cooldown, rate limits, and secure email dispatch) ===
        // After hierarchy/platform authorization above, elevate cross-tenant setup token persistence
        // so parent-tenant users resending for descendant-tenant users pass RLS WITH CHECK.
        var needsCrossTenantWrite =
            !_currentUser.TenantId.HasValue || user.TenantId != _currentUser.EffectiveTenantId;
        using var writeScope = needsCrossTenantWrite
            ? _rlsElevation?.Begin(
                RlsElevationReason.PlatformCrossTenant,
                "ResendAccountSetupEmailCommandHandler.AuthorizedResend"
            )
            : null;
        var resendResult = await _accountSetupService.ResendSetupEmailAsync(user, ct);

        if (!resendResult.Success || !resendResult.EmailSent)
        {
            var errorCode = string.IsNullOrWhiteSpace(resendResult.ErrorCode)
                ? (
                    !resendResult.EmailSent && resendResult.Success
                        ? ErrorCodes.ServiceUnavailable
                        : ErrorCodes.RateLimitExceeded
                )
                : resendResult.ErrorCode;

            var error = resendResult.ErrorType switch
            {
                ErrorType.Conflict => Error.Conflict(errorCode, resendResult.Message),
                ErrorType.ServiceUnavailable => Error.ServiceUnavailable(
                    errorCode,
                    resendResult.Message
                ),
                ErrorType.Forbidden => Error.Forbidden(errorCode, resendResult.Message),
                ErrorType.NotFound => Error.NotFound(errorCode, resendResult.Message),
                _ => !resendResult.EmailSent && resendResult.Success
                    ? Error.ServiceUnavailable(errorCode, resendResult.Message)
                    : Error.Validation(errorCode, resendResult.Message),
            };

            return Result.Failure(error);
        }

        _logger.LogInformation(
            "Successfully resent account setup email for user {UserId} ({MaskedEmail}) by caller {CallerId}",
            user.Id,
            AccountSetupSecurityHelper.MaskEmail(user.Email),
            _currentUser.Id
        );

        return Result.Success();
    }
}
