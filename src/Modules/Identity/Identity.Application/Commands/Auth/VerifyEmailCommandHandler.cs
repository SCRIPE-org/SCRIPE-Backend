using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for <see cref="VerifyEmailCommand"/>.
/// Scopes verification to the active tenant, enforces principal and tenant health, mutates tracked
/// entities without clobbering navigation concurrency tokens, and returns uniform errors on failure.
/// </summary>
public sealed class VerifyEmailCommandHandler : IRequestHandler<VerifyEmailCommand, Result>
{
    private readonly IOtpService _otpService;
    private readonly ICustomerAccountRepository _customerAccountRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser? _currentUser;
    private readonly IIdEncryptionService? _idEncryption;
    private readonly ITenantRepository? _tenantRepository;

    /// <summary>
    /// Initializes a new instance of the <see cref="VerifyEmailCommandHandler"/> class.
    /// </summary>
    public VerifyEmailCommandHandler(
        IOtpService otpService,
        ICustomerAccountRepository customerAccountRepository,
        IIdentityUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser? currentUser = null,
        IIdEncryptionService? idEncryption = null,
        ITenantRepository? tenantRepository = null
    )
    {
        _otpService = otpService;
        _customerAccountRepository = customerAccountRepository;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _tenantRepository = tenantRepository;
    }

    /// <summary>
    /// Handles the verify email operation.
    /// </summary>
    public async Task<Result> Handle(VerifyEmailCommand request, CancellationToken ct)
    {
        var (invalidScope, activeTenantId) =
            await CustomerAccountAmbientTenantResolver.ResolveAsync(
                request.TenantId,
                request.TenantCode,
                _currentUser,
                _idEncryption,
                _tenantRepository,
                ct
            );
        if (invalidScope)
        {
            return Result.Failure(
                Error.Validation(ErrorCodes.OtpInvalidOrExpired, _l["otp.invalidOrExpired"])
            );
        }

        var result = await _otpService.VerifyOtpAsync(
            request.Email,
            request.Code,
            OtpPurpose.EmailVerification,
            ct
        );
        if (!result.IsValid)
        {
            return Result.Failure(
                Error.Validation(ErrorCodes.OtpInvalidOrExpired, _l["otp.invalidOrExpired"])
            );
        }

        var trackedCustomerAccount = await _customerAccountRepository.GetByEmailForVerificationAsync(
            request.Email,
            activeTenantId,
            ct
        );
        var customerAccount = trackedCustomerAccount
            ?? await _customerAccountRepository.GetByEmailAsync(request.Email, activeTenantId, ct);

        if (
            customerAccount is null
            || !await CustomerAccountAmbientTenantResolver.IsEligibleForVerificationAsync(
                customerAccount,
                _tenantRepository,
                ct
            )
        )
        {
            return Result.Failure(
                Error.Validation(ErrorCodes.OtpInvalidOrExpired, _l["otp.invalidOrExpired"])
            );
        }

        customerAccount.IsEmailVerified = true;
        if (trackedCustomerAccount is null)
        {
            _customerAccountRepository.Update(customerAccount);
        }

        await _otpService.InvalidateAllOtpsAsync(request.Email, OtpPurpose.EmailVerification, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
