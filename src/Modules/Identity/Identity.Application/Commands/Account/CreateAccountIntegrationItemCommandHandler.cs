using System.Security.Cryptography;
using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Identity.Application.Abstractions;
using Identity.Application.Behaviors;
using Identity.Application.DTOs.Account;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Command handler for <see cref="CreateAccountIntegrationItemCommand"/>.
/// Creates a database-backed SHA-256 Personal Access Token (<c>scr_pat_...</c>) and dispatches a Security notification.
/// </summary>
public sealed class CreateAccountIntegrationItemCommandHandler
    : IRequestHandler<
        CreateAccountIntegrationItemCommand,
        Result<CreatedAccountIntegrationItemResultDto>
    >
{
    private readonly ICurrentUser _currentUser;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IAuditService _auditService;
    private readonly ILocalizer _l;
    private readonly INotificationService? _notificationService;
    private readonly IAdminRepository? _adminRepository;
    private readonly IPermissionRepository? _permissionRepository;
    private readonly ITenantPermissionRepository? _tenantPermissionRepository;
    private readonly IFeatureChecker? _featureChecker;
    private readonly IQuotaCounterService? _quotaCounterService;
    private readonly ILogger<CreateAccountIntegrationItemCommandHandler>? _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="CreateAccountIntegrationItemCommandHandler"/>.
    /// </summary>
    public CreateAccountIntegrationItemCommandHandler(
        ICurrentUser currentUser,
        ISovereignAccountRepository sovereignRepository,
        IIdentityUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        IAuditService auditService,
        ILocalizer localizer,
        INotificationService? notificationService = null,
        IAdminRepository? adminRepository = null,
        IPermissionRepository? permissionRepository = null,
        ITenantPermissionRepository? tenantPermissionRepository = null,
        IFeatureChecker? featureChecker = null,
        IQuotaCounterService? quotaCounterService = null,
        ILogger<CreateAccountIntegrationItemCommandHandler>? logger = null
    )
    {
        _currentUser = currentUser;
        _sovereignRepository = sovereignRepository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _auditService = auditService;
        _l = localizer;
        _notificationService = notificationService;
        _adminRepository = adminRepository;
        _permissionRepository = permissionRepository;
        _tenantPermissionRepository = tenantPermissionRepository;
        _featureChecker = featureChecker;
        _quotaCounterService = quotaCounterService;
        _logger = logger;
    }

    /// <summary>
    /// Handles creation of an integration item and returns its one-time token details.
    /// </summary>
    public async Task<Result<CreatedAccountIntegrationItemResultDto>> Handle(
        CreateAccountIntegrationItemCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is not Guid adminId)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);

        var p = request.Payload;
        if (!string.Equals(p.ItemType, "PAT", StringComparison.OrdinalIgnoreCase))
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Only Personal Access Tokens (PAT) are supported."
            );
        }

        if (
            !AccountScopePolicyHelper.TryValidateCidrs(
                p.AllowedCidrs,
                out var allowedCidrs,
                out var cidrError
            )
        )
        {
            return cidrError!;
        }

        var admin = _adminRepository is not null
            ? await _adminRepository.GetWithRolesAsync(adminId, ct)
            : null;
        if (_adminRepository is not null && admin is null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

        var tenantId = admin?.TenantId ?? _currentUser.TenantId;
        if (tenantId is Guid tid && tid != Guid.Empty)
        {
            if (
                _featureChecker is not null
                && !await AccountFeatureGateEvaluator.IsIntegrationsApiKeysEnabledAsync(
                    _featureChecker,
                    tid,
                    ct
                )
            )
            {
                return Error.Forbidden(
                    "Entitlements.FeatureDisabled",
                    "Personal Access Tokens are not enabled for your organization's subscription tier."
                );
            }

            var maxLimit = _featureChecker is not null
                ? await _featureChecker.GetLimitAsync(
                    tid,
                    "Integrations.ApiKeys.MaxPerTenant",
                    ct
                )
                : -1;
            QuotaStatusSnapshot? snapshot = null;
            if (_quotaCounterService is not null)
            {
                snapshot = await _quotaCounterService.GetQuotaStatusAsync(
                    tid,
                    QuotaResourceTypes.ApiKey,
                    ct
                );
                if (
                    snapshot is not null
                    && snapshot.IsEnforced
                    && maxLimit < 0
                    && snapshot.MaxLimit >= 0
                )
                {
                    maxLimit = snapshot.MaxLimit;
                }
            }

            if (maxLimit >= 0)
            {
                var nowUtc = DateTime.UtcNow;
                var existingPats =
                    (await _sovereignRepository.GetPersonalAccessTokensAsync(adminId, ct)) ?? [];
                var activePatCount = existingPats.Count(patItem =>
                    !patItem.IsDeleted
                    && patItem.RevokedAtUtc is null
                    && patItem.ExpiresAtUtc > nowUtc
                );
                var effectiveCount =
                    snapshot is not null && snapshot.IsEnforced
                        ? Math.Max(activePatCount, snapshot.Used + snapshot.Reserved)
                        : activePatCount;

                if (
                    effectiveCount >= maxLimit
                    || (
                        snapshot is not null
                        && snapshot.IsEnforced
                        && snapshot.MaxLimit >= 0
                        && snapshot.RemainingSlots <= 0
                    )
                )
                {
                    return Error.Validation(
                        ErrorCodes.QuotaExceeded,
                        $"Personal Access Token quota reached ({effectiveCount}/{maxLimit}). Revoke an existing token or upgrade your subscription tier."
                    );
                }
            }
        }

        var capability = await AccountScopePolicyHelper.ResolveCallerCapabilitiesAsync(
            admin,
            _currentUser,
            _permissionRepository,
            _tenantPermissionRepository,
            ct
        );

        capability = await AccountFeatureGateEvaluator.FilterCapabilitiesByFeaturesAsync(
            capability,
            tenantId,
            _featureChecker,
            ct
        );

        if (
            !AccountScopePolicyHelper.TryValidateRequestedPermissions(
                p.Scopes,
                capability,
                defaultToReadOnlyWhenNull: true,
                out var scopes,
                out var scopeError
            )
        )
        {
            return scopeError!;
        }

        var rawPat =
            $"scr_pat_{Convert.ToHexString(RandomNumberGenerator.GetBytes(20)).ToLowerInvariant()}";
        var prefix = $"{rawPat[..14]}...";

        var pat = new PersonalAccessToken
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            TenantId = tenantId,
            Name = p.Name.Trim(),
            Description = string.IsNullOrWhiteSpace(p.Description) ? null : p.Description.Trim(),
            TokenPrefix = prefix,
            TokenHash = SovereignAccountSecurityEvaluator.HashSha256(rawPat),
            ScopesJson = JsonSerializer.Serialize(scopes),
            AllowedCidrsJson = allowedCidrs.Count > 0 ? JsonSerializer.Serialize(allowedCidrs) : null,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(Math.Clamp(p.ExpiresInDays, 1, 365)),
        };

        await _sovereignRepository.AddPersonalAccessTokenAsync(pat, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        if (tenantId is Guid savedTid && savedTid != Guid.Empty && _quotaCounterService is not null)
        {
            await _quotaCounterService.IncrementUsedAsync(
                savedTid,
                QuotaResourceTypes.ApiKey,
                ct
            );
        }

        await _auditService.LogSecurityEventAsync(
            "Account.PersonalAccessTokenCreated",
            JsonSerializer.Serialize(
                new
                {
                    AdminId = adminId,
                    PatId = pat.Id,
                    pat.Name,
                    Scopes = scopes,
                    AllowedCidrsCount = allowedCidrs.Count,
                }
            ),
            ct
        );

        if (_notificationService is not null)
        {
            try
            {
                await _notificationService.SendAsync(
                    "Personal Access Token (PAT) Generated",
                    $"A new API Personal Access Token '{pat.Name}' ({prefix}) was created on your account.",
                    NotificationType.Warning,
                    NotificationTarget.User,
                    userId: adminId,
                    tenantId: _currentUser.TenantId,
                    category: NotificationCategory.Security,
                    actionUrl: "/account/integrations",
                    ct: ct
                );
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger?.LogWarning(
                    ex,
                    "Post-commit PAT creation notification failed for admin {AdminId}.",
                    adminId
                );
            }
        }

        return new CreatedAccountIntegrationItemResultDto(
            _idEncryption.Encrypt(pat.Id),
            "PAT",
            pat.Name,
            prefix,
            rawPat,
            pat.CreatedAt
        );
    }
}
