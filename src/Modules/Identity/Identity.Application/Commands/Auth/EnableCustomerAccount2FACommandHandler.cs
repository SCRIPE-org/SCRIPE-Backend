using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions; // Added missing import
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Executes the business operations for processing the <see cref="EnableCustomerAccount2FACommand"/> command.
/// Integrates with atomic database tracking changes, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class EnableCustomerAccount2FACommandHandler
    : IRequestHandler<EnableCustomerAccount2FACommand, Result<Enable2FAResult>>
{
    private readonly ICustomerAccountRepository _customerAccountRepository;
    private readonly ITfaService _tfaService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IDataScopeService _dataScopeService;
    private readonly IFeatureChecker _featureChecker;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="EnableCustomerAccount2FACommandHandler"/> class.
    /// </summary>
    public EnableCustomerAccount2FACommandHandler(
        ICustomerAccountRepository customerAccountRepository,
        ITfaService tfaService,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IDataScopeService dataScopeService,
        IFeatureChecker featureChecker,
        ILocalizer localizer
    )
    {
        _customerAccountRepository = customerAccountRepository;
        _tfaService = tfaService;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _dataScopeService = dataScopeService;
        _featureChecker = featureChecker;
        _l = localizer;
    }

    /// <summary>
    /// Handles the enable user2 f a operation.
    /// </summary>
    public async Task<Result<Enable2FAResult>> Handle(
        EnableCustomerAccount2FACommand request,
        CancellationToken ct
    )
    {
        // Feature gate: 2FA must be enabled for this tenant
        if (_currentUser.TenantId.HasValue)
        {
            var isEnabled = await _featureChecker.IsEnabledAsync(
                _currentUser.TenantId.Value,
                "Identity.2FA.Enabled",
                ct
            );
            if (!isEnabled)
                return Result.Failure<Enable2FAResult>(
                    Error.Forbidden(ErrorCodes.Forbidden, _l["feature.notAvailable"])
                );
        }

        var customerAccount = await _customerAccountRepository.GetByIdAsync(
            request.CustomerAccountId,
            ct
        );
        if (customerAccount == null)
        {
            return Result.Failure<Enable2FAResult>(
                Error.NotFound(ErrorCodes.NotFound, _l.NotFound("customerAccount"))
            );
        }

        // Allow self-service or an authorized operational user
        if (customerAccount.Id != _currentUser.Id)
        {
            // Acting on a customer account requires permission and scope access
            var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
                "customer-accounts.update",
                ct
            );
            if (accessibleTenantIds != null)
            {
                if (!accessibleTenantIds.Contains(customerAccount.TenantId))
                {
                    return Result.Failure<Enable2FAResult>(
                        Error.NotFound(ErrorCodes.NotFound, _l.NotFound("customerAccount"))
                    );
                }
            }
        }

        if (customerAccount.IsTwoFactorEnabled)
        {
            return Result.Failure<Enable2FAResult>(
                Error.Conflict(ErrorCodes.TwoFactorAlreadyEnabled, _l["twoFactor.alreadyEnabled"])
            );
        }

        // 1. Generate Setup Info (Secret + QR Code)
        var setupInfo = _tfaService.GenerateSetupInfo(
            customerAccount.Email ?? customerAccount.Username
        );

        // 2. Generate Backup Codes
        var backupCodes = _tfaService.GenerateBackupCodes();

        // 3. Hash Backup Codes for storage
        var hashedBackupCodes = backupCodes.Select(c => _tfaService.HashBackupCode(c)).ToList();

        // 4. Store protected secret and hashed backup codes (don't enable yet)
        var persistedSecret = _tfaService.ProtectSecret(setupInfo.Secret);
        if (string.IsNullOrEmpty(persistedSecret))
            persistedSecret = setupInfo.Secret;
        customerAccount.TwoFactorSecret = persistedSecret; // Plaintext QR/ManualEntryKey returned below
        customerAccount.BackupCodesJson = JsonSerializer.Serialize(hashedBackupCodes);
        // Note: IsTwoFactorEnabled remains false until the customer confirms with ConfirmCustomerAccount2FACommand

        _customerAccountRepository.Update(customerAccount);
        await _unitOfWork.SaveChangesAsync(ct);

        return new Enable2FAResult(
            QrCodeDataUri: setupInfo.QrCodeDataUri,
            ManualEntryKey: setupInfo.ManualEntryKey,
            BackupCodes: backupCodes
        );
    }
}
