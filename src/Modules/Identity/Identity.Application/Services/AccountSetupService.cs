using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Services;

/// <summary>
/// Production-grade implementation of account setup resend with strict cooldown and sliding window rate limiting.
/// </summary>
public sealed class AccountSetupService : IAccountSetupService
{
    private const int CooldownSeconds = 60;
    private const int MaxEmailsPerHour = 3;

    private readonly IUserRepository _adminRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IEmailSender _emailSender;
    private readonly ITenantUrlResolver _urlResolver;
    private readonly ICacheService _cacheService;
    private readonly ILogger<AccountSetupService> _logger;

    /// <summary>Initializes a new instance of <see cref="AccountSetupService"/>.</summary>
    public AccountSetupService(
        IUserRepository adminRepository,
        IIdentityUnitOfWork unitOfWork,
        IEmailSender emailSender,
        ITenantUrlResolver urlResolver,
        ICacheService cacheService,
        ILogger<AccountSetupService> logger
    )
    {
        _adminRepository = adminRepository;
        _unitOfWork = unitOfWork;
        _emailSender = emailSender;
        _urlResolver = urlResolver;
        _cacheService = cacheService;
        _logger = logger;
    }

    /// <summary>Resends an account setup activation email if cooldown and hourly limits permit.</summary>
    public async Task<AccountSetupResendResult> ResendSetupEmailAsync(
        global::Identity.Domain.Entities.User admin,
        CancellationToken ct = default
    )
    {
        var maskedEmail = AccountSetupSecurityHelper.MaskEmail(admin.Email);

        if (admin.IsAccountActivated)
        {
            return new AccountSetupResendResult(
                Success: false,
                EmailSent: false,
                MaskedEmail: maskedEmail,
                CooldownRemainingSeconds: null,
                Message: "Account is already activated.",
                ErrorCode: ErrorCodes.OperationConflict,
                ErrorType: ErrorType.Conflict
            );
        }

        if (string.IsNullOrWhiteSpace(admin.Email))
        {
            return new AccountSetupResendResult(
                Success: false,
                EmailSent: false,
                MaskedEmail: string.Empty,
                CooldownRemainingSeconds: null,
                Message: "Admin does not have an email address configured.",
                ErrorCode: ErrorCodes.Required,
                ErrorType: ErrorType.Validation
            );
        }

        var cooldownKey = $"auth:account_setup_cooldown:{admin.Id}";
        var rateLimitKey = $"auth:account_setup_ratelimit:{admin.Id}";

        // 1. Check 60-second cooldown
        var cooldownState = await _cacheService.GetAsync<AccountSetupCooldownState>(
            cooldownKey,
            ct
        );
        if (cooldownState != null)
        {
            var elapsed = DateTime.UtcNow - cooldownState.SentAtUtc;
            var remaining = Math.Max(1, (int)Math.Ceiling(CooldownSeconds - elapsed.TotalSeconds));
            return new AccountSetupResendResult(
                Success: false,
                EmailSent: false,
                MaskedEmail: maskedEmail,
                CooldownRemainingSeconds: remaining,
                Message: $"Your account setup is pending. An activation link was recently sent to {maskedEmail}. Please wait {remaining} seconds before requesting another email.",
                ErrorCode: ErrorCodes.RateLimitExceeded,
                ErrorType: ErrorType.Validation
            );
        }

        // 2. Check sliding-window hourly limit (max 3 per hour)
        var rateLimitState = await _cacheService.GetAsync<AccountSetupRateLimitState>(
            rateLimitKey,
            ct
        );
        if (rateLimitState != null && rateLimitState.Count >= MaxEmailsPerHour)
        {
            return new AccountSetupResendResult(
                Success: false,
                EmailSent: false,
                MaskedEmail: maskedEmail,
                CooldownRemainingSeconds: null,
                Message: $"Your account setup is pending. An activation link has been sent to {maskedEmail}. The maximum resend limit ({MaxEmailsPerHour} per hour) has been reached. Please check your existing emails or contact your administrator.",
                ErrorCode: ErrorCodes.RateLimitExceeded,
                ErrorType: ErrorType.Validation
            );
        }

        // 3. Snapshot prior token state so transient email failures never strand existing invite links
        var previousTokenHash = admin.AccountSetupTokenHash;
        var previousTokenExpiry = admin.AccountSetupTokenExpiry;
        var previousFailedAttempts = admin.AccountSetupTokenFailedAttempts;

        // 4. Generate fresh cryptographically secure 32-byte setup token
        var rawToken = AccountSetupSecurityHelper.GenerateSecureToken();
        var tokenHash = AccountSetupSecurityHelper.HashToken(rawToken);

        admin.AccountSetupTokenHash = tokenHash;
        admin.AccountSetupTokenExpiry = DateTime.UtcNow.AddHours(24);
        admin.AccountSetupTokenFailedAttempts = 0;

        _adminRepository.Update(admin);
        await _unitOfWork.SaveChangesAsync(ct);

        // 5. Resolve tenant-aware setup URL and dispatch email (no cooldown/limit penalty on failure)
        var emailDispatched = await TryResolveAndSendSetupEmailAsync(admin, rawToken, ct);
        if (!emailDispatched)
        {
            admin.AccountSetupTokenHash = previousTokenHash;
            admin.AccountSetupTokenExpiry = previousTokenExpiry;
            admin.AccountSetupTokenFailedAttempts = previousFailedAttempts;
            _adminRepository.Update(admin);
            await _unitOfWork.SaveChangesAsync(ct);

            return new AccountSetupResendResult(
                Success: false,
                EmailSent: false,
                MaskedEmail: maskedEmail,
                CooldownRemainingSeconds: null,
                Message: $"Your account setup is pending, but we couldn't send an activation email to {maskedEmail} right now. Please retry shortly or contact your administrator.",
                ErrorCode: ErrorCodes.ServiceUnavailable,
                ErrorType: ErrorType.ServiceUnavailable
            );
        }

        // 6. Record 60-second cooldown
        await _cacheService.SetAsync(
            cooldownKey,
            new AccountSetupCooldownState(DateTime.UtcNow),
            TimeSpan.FromSeconds(CooldownSeconds),
            ct
        );

        // 7. Record / increment hourly window
        await RecordRateLimitWindowAsync(rateLimitKey, rateLimitState, admin, ct);

        return new AccountSetupResendResult(
            Success: true,
            EmailSent: true,
            MaskedEmail: maskedEmail,
            CooldownRemainingSeconds: CooldownSeconds,
            Message: $"A fresh activation link has been sent to {maskedEmail}. Please check your inbox to complete your setup."
        );
    }

    private async Task<bool> TryResolveAndSendSetupEmailAsync(
        global::Identity.Domain.Entities.User admin,
        string rawToken,
        CancellationToken ct
    )
    {
        try
        {
            var setupPath = $"setup-account#token={Uri.EscapeDataString(rawToken)}";
            var accountSetupUrl =
                admin.TenantId.HasValue && admin.Tenant != null
                    ? await _urlResolver.GetTenantUrlAsync(
                        admin.TenantId.Value,
                        admin.Tenant.Code,
                        setupPath,
                        ct
                    )
                    : _urlResolver.GetPlatformUrl(setupPath);

            var tenantName = admin.Tenant?.Name ?? "Your Organization";
            var placeholders = new Dictionary<string, string>
            {
                { "TenantName", tenantName },
                { "Username", admin.Username },
                { "SetupUrl", accountSetupUrl },
                { "ExpiryHours", "24" },
            };

            await _emailSender
                .ForRole(EmailSenderRole.Support)
                .SendTemplatedEmailAsync(
                    admin.Email.Trim().ToLowerInvariant(),
                    "AccountSetup",
                    placeholders,
                    ct
                );
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to dispatch account setup email to {MaskedEmail} for admin {AdminId}",
                AccountSetupSecurityHelper.MaskEmail(admin.Email),
                admin.Id
            );
            return false;
        }
    }

    private async Task RecordRateLimitWindowAsync(
        string rateLimitKey,
        AccountSetupRateLimitState? rateLimitState,
        global::Identity.Domain.Entities.User admin,
        CancellationToken ct
    )
    {
        var newCount = (rateLimitState?.Count ?? 0) + 1;
        var windowStart = rateLimitState?.WindowStartUtc ?? DateTime.UtcNow;
        var remainingWindow = TimeSpan.FromHours(1) - (DateTime.UtcNow - windowStart);
        if (remainingWindow <= TimeSpan.Zero)
        {
            remainingWindow = TimeSpan.FromHours(1);
        }

        await _cacheService.SetAsync(
            rateLimitKey,
            new AccountSetupRateLimitState(newCount, windowStart),
            remainingWindow,
            ct
        );

        _logger.LogInformation(
            "Account setup email dispatched for admin {AdminId} ({MaskedEmail}), attempt {Attempt}/{Max}",
            admin.Id,
            AccountSetupSecurityHelper.MaskEmail(admin.Email),
            newCount,
            MaxEmailsPerHour
        );
    }
}
