using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Single authoritative service for validating and executing principal password mutations,
/// recording and enforcing password history, revoking active sessions, emitting audit trails,
/// and dispatching password-change security alerts.
/// </summary>
public sealed partial class PasswordMutationService : IPasswordMutationService
{
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITenantPasswordValidator _passwordValidator;
    private readonly ISecurityPolicyService _securityPolicyService;
    private readonly IPasswordHistoryRepository _passwordHistoryRepository;
    private readonly IUserRepository _adminRepository;
    private readonly ICustomerAccountRepository _customerAccountRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAccountRevocationCache _revocationCache;
    private readonly IAuditHubSubscriptionRegistry _auditHubSubscriptions;
    private readonly IAuditService _auditService;
    private readonly IEmailSender _emailSender;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly ILogger<PasswordMutationService> _logger;
    private readonly ISudoService? _sudoService;

    /// <summary>
    /// Initializes a new instance of <see cref="PasswordMutationService"/>.
    /// </summary>
    public PasswordMutationService(
        IPasswordHasher passwordHasher,
        ITenantPasswordValidator passwordValidator,
        ISecurityPolicyService securityPolicyService,
        IPasswordHistoryRepository passwordHistoryRepository,
        IUserRepository adminRepository,
        ICustomerAccountRepository customerAccountRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IIdentityUnitOfWork unitOfWork,
        IAccountRevocationCache revocationCache,
        IAuditHubSubscriptionRegistry auditHubSubscriptions,
        IAuditService auditService,
        IEmailSender emailSender,
        ICurrentUser currentUser,
        ILocalizer localizer,
        ILogger<PasswordMutationService> logger,
        ISudoService? sudoService = null
    )
    {
        _passwordHasher = passwordHasher;
        _passwordValidator = passwordValidator;
        _securityPolicyService = securityPolicyService;
        _passwordHistoryRepository = passwordHistoryRepository;
        _adminRepository = adminRepository;
        _customerAccountRepository = customerAccountRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _unitOfWork = unitOfWork;
        _revocationCache = revocationCache;
        _auditHubSubscriptions = auditHubSubscriptions;
        _auditService = auditService;
        _emailSender = emailSender;
        _currentUser = currentUser;
        _l = localizer;
        _logger = logger;
        _sudoService = sudoService;
    }

    /// <inheritdoc />
    public async Task<Result> ValidatePasswordCandidateAsync(
        PasswordPrincipalType principalType,
        Guid? principalId,
        string? currentPasswordHash,
        string newPassword,
        Guid? tenantId,
        PasswordValidationContext? context = null,
        bool checkCurrentAndHistory = true,
        CancellationToken ct = default
    )
    {
        var effectiveContext = context is null
            ? new PasswordValidationContext(TenantId: tenantId)
            : context with
            {
                TenantId = context.TenantId ?? tenantId,
            };

        var complexityResult = await _passwordValidator.ValidateAsync(
            newPassword,
            tenantId,
            effectiveContext,
            ct
        ) ?? await _passwordValidator.ValidateAsync(newPassword, tenantId, ct);
        if (complexityResult is null)
        {
            throw new InvalidOperationException(
                "ITenantPasswordValidator.ValidateAsync returned null."
            );
        }
        if (complexityResult.IsFailure)
        {
            return complexityResult.Error;
        }

        if (!checkCurrentAndHistory)
        {
            return Result.Success();
        }

        if (
            !string.IsNullOrEmpty(currentPasswordHash)
            && _passwordHasher.Verify(newPassword, currentPasswordHash)
        )
        {
            return Error.Validation(ErrorCodes.PasswordHistoryReuse, _l["password.sameAsCurrent"]);
        }

        var policy = await _securityPolicyService.GetPasswordPolicyAsync(tenantId, ct);
        if (policy?.HistoryCount > 0 && principalId.HasValue)
        {
            var recentHashes = await _passwordHistoryRepository.GetRecentHashesAsync(
                principalType,
                principalId.Value,
                policy.HistoryCount,
                ct
            );

            foreach (var oldHash in recentHashes)
            {
                if (_passwordHasher.Verify(newPassword, oldHash))
                {
                    return Error.Validation(
                        ErrorCodes.PasswordHistoryReuse,
                        _l["password.historyReuse", new { count = policy.HistoryCount }]
                    );
                }
            }
        }

        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result<PasswordMutationOutcome>> MutateAdminPasswordAsync(
        global::Identity.Domain.Entities.User admin,
        string newPassword,
        PasswordMutationOptions options,
        CancellationToken ct = default
    )
    {
        var guardError = CheckImpersonationAndCurrentPassword(admin.PasswordHash, options);
        if (guardError is not null)
        {
            return guardError;
        }

        var effectiveTenantId = options.ValidationContext?.TenantId ?? admin.TenantId;
        var validationContext = BuildAdminValidationContext(admin, options.ValidationContext);
        var candidateResult = await ValidatePasswordCandidateAsync(
            PasswordPrincipalType.User,
            admin.Id,
            admin.PasswordHash,
            newPassword,
            effectiveTenantId,
            validationContext,
            checkCurrentAndHistory: true,
            ct
        );
        if (candidateResult.IsFailure)
        {
            return candidateResult.Error;
        }

        var now = DateTime.UtcNow;
        var previousHash = admin.PasswordHash;
        var newHash = _passwordHasher.Hash(newPassword);
        var recipientEmail = admin.Email;
        var displayName = admin.FirstName ?? admin.Username;
        var username = admin.Username;

        admin.PasswordHash = newHash;
        admin.PasswordLastChanged = now;
        if (options.SetMustChangePassword)
        {
            admin.MustChangePassword = true;
        }
        else if (options.ClearMustChangePassword)
        {
            admin.MustChangePassword = false;
        }

        if (options.UnlockAccount)
        {
            admin.FailedLoginAttempts = 0;
            admin.LockoutEnd = null;
        }

        _adminRepository.MarkPasswordCredentialsUpdated(admin);

        if (options.RecordHistory)
        {
            await AppendPasswordHistoryAsync(
                PasswordPrincipalType.User,
                admin.Id,
                previousHash,
                newHash,
                effectiveTenantId,
                now,
                ct
            );
        }

        using var rlsScope = BeginPreAuthScopeIfUnauthenticated(
            "PasswordMutationService.MutateAdminPasswordAsync"
        );
        if (options.RevokeAllSessions)
        {
            await _refreshTokenRepository.RevokeAllForAdminAsync(
                admin.Id,
                ResolveRevocationReason(options),
                ct
            );
        }

        DateTimeOffset? revocationCutoff = null;
        if (options.CommitUnitOfWork)
        {
            await _unitOfWork.SaveChangesAsync(ct);
            revocationCutoff = await PublishPasswordChangedSideEffectsAsync(
                PasswordPrincipalType.User,
                admin.Id,
                recipientEmail,
                displayName,
                username,
                options.Kind,
                options.MarkRevocationCache,
                options.SendNotificationEmail,
                options.AuditDetailJson,
                ct
            );
        }

        return new PasswordMutationOutcome(
            admin.Id,
            PasswordPrincipalType.User,
            now,
            revocationCutoff
        );
    }
}
