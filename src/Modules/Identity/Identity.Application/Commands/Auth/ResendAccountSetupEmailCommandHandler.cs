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
/// Resends the account setup email to a tenant admin.
/// Validates hierarchy permissions, enforces cooldowns &amp; rate limits, and dispatches fresh credentials setup.
/// </summary>
public sealed class ResendAccountSetupEmailCommandHandler
    : IRequestHandler<ResendAccountSetupEmailCommand, Result>
{
    private readonly IAdminRepository _adminRepository;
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
        IAdminRepository adminRepository,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ITenantHierarchyService tenantHierarchyService,
        IAccountSetupService accountSetupService,
        ILogger<ResendAccountSetupEmailCommandHandler> logger,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _adminRepository = adminRepository;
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
        // === 1. DECRYPT AND VALIDATE ADMIN ID ===
        if (string.IsNullOrWhiteSpace(request.AdminId))
        {
            return Result.Failure(
                Error.Validation(ErrorCodes.ValidationFailed, "Admin ID is required")
            );
        }

        var decryptedAdminId = _idEncryption.TryDecrypt(request.AdminId);
        if (decryptedAdminId is null)
        {
            return Result.Failure(
                Error.Validation(ErrorCodes.ValidationFailed, "Invalid admin ID")
            );
        }
        var adminId = decryptedAdminId.Value;

        // === 2. LOAD ADMIN WITH TENANT (scoped lookup so hierarchy check can validate target tenant) ===
        Identity.Domain.Entities.Admin? admin;
        using (
            var lookupScope = _rlsElevation?.Begin(
                RlsElevationReason.IdentityResolution,
                "ResendAccountSetupEmailCommandHandler.LoadTargetAdmin"
            )
        )
        {
            admin = await _adminRepository.GetByIdForAccountSetupAsync(adminId, ct);
        }
        if (admin == null)
        {
            return Result.Failure(Error.NotFound(ErrorCodes.NotFound, "Admin not found"));
        }

        // === 3. HIERARCHY & AUTHORIZATION SCOPE CHECK ===
        // Platform admins (TenantId == null) can manage any admin across all tenants.
        // Tenant admins can only manage admins belonging to their own tenant or descendant sub-tenants.
        if (_currentUser.TenantId.HasValue)
        {
            if (!admin.TenantId.HasValue)
            {
                return Result.Failure(
                    Error.Forbidden(
                        ErrorCodes.Forbidden,
                        "Tenant administrators cannot resend setup for platform administrators."
                    )
                );
            }

            var isAllowed = await _tenantHierarchyService.IsDescendantOrSameAsync(
                _currentUser.TenantId.Value,
                admin.TenantId.Value,
                ct
            );

            if (!isAllowed)
            {
                _logger.LogWarning(
                    "Security: Tenant {CallerTenantId} attempted unauthorized resend for admin {TargetAdminId} in tenant {TargetTenantId}",
                    _currentUser.TenantId.Value,
                    admin.Id,
                    admin.TenantId.Value
                );

                return Result.Failure(
                    Error.Forbidden(
                        ErrorCodes.Forbidden,
                        "You do not have permission to manage administrators for this tenant."
                    )
                );
            }
        }

        // === 4. DELEGATE RESEND (enforcing cooldown, rate limits, and secure email dispatch) ===
        // After hierarchy/platform authorization above, elevate cross-tenant setup token persistence
        // so parent-tenant admins resending for descendant-tenant admins pass RLS WITH CHECK.
        var needsCrossTenantWrite =
            !_currentUser.TenantId.HasValue || admin.TenantId != _currentUser.EffectiveTenantId;
        using var writeScope = needsCrossTenantWrite
            ? _rlsElevation?.Begin(
                RlsElevationReason.PlatformCrossTenant,
                "ResendAccountSetupEmailCommandHandler.AuthorizedResend"
            )
            : null;
        var resendResult = await _accountSetupService.ResendSetupEmailAsync(admin, ct);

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
            "Successfully resent account setup email for admin {AdminId} ({MaskedEmail}) by caller {CallerId}",
            admin.Id,
            AccountSetupSecurityHelper.MaskEmail(admin.Email),
            _currentUser.Id
        );

        return Result.Success();
    }
}
