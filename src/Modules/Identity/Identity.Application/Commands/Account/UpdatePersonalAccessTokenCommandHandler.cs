using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Account;
using Identity.Application.Services;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Command handler for <see cref="UpdatePersonalAccessTokenCommand"/>.
/// Enforces ownership, tenant feature gating, least-privilege scope bounds, and CIDR perimeter rules
/// while updating an active Personal Access Token configuration under Sudo protection.
/// </summary>
public sealed class UpdatePersonalAccessTokenCommandHandler
    : IRequestHandler<UpdatePersonalAccessTokenCommand, Result<AccountPersonalAccessTokenDto>>
{
    private readonly ICurrentUser _currentUser;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IAuditService _auditService;
    private readonly ILocalizer _l;
    private readonly IUserRepository? _userRepository;
    private readonly IPermissionRepository? _permissionRepository;
    private readonly ITenantPermissionRepository? _tenantPermissionRepository;
    private readonly IFeatureChecker? _featureChecker;
    private readonly TenantCredentialUsage? _usage;
    private readonly IQuotaCounterService? _counters;

    /// <summary>
    /// Initializes a new instance of <see cref="UpdatePersonalAccessTokenCommandHandler"/>.
    /// </summary>
    public UpdatePersonalAccessTokenCommandHandler(
        ICurrentUser currentUser,
        ISovereignAccountRepository sovereignRepository,
        IIdentityUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        IAuditService auditService,
        ILocalizer localizer,
        IUserRepository? userRepository = null,
        IPermissionRepository? permissionRepository = null,
        ITenantPermissionRepository? tenantPermissionRepository = null,
        IFeatureChecker? featureChecker = null,
        TenantCredentialUsage? usage = null,
        IQuotaCounterService? counters = null
    )
    {
        _currentUser = currentUser;
        _sovereignRepository = sovereignRepository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _auditService = auditService;
        _l = localizer;
        _userRepository = userRepository;
        _permissionRepository = permissionRepository;
        _tenantPermissionRepository = tenantPermissionRepository;
        _featureChecker = featureChecker;
        _usage = usage;
        _counters = counters;
    }

    /// <summary>
    /// Updates metadata, scopes, CIDRs, and optional expiration for an active Personal Access Token.
    /// </summary>
    public async Task<Result<AccountPersonalAccessTokenDto>> Handle(
        UpdatePersonalAccessTokenCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is not Guid userId)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);

        if (
            _idEncryption.TryDecrypt(request.EncryptedPatId) is not Guid patId
            || patId == Guid.Empty
        )
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Invalid Personal Access Token identifier."
            );
        }

        var p = request.Payload;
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

        var user = _userRepository is not null
            ? await _userRepository.GetWithRolesAsync(userId, ct)
            : null;
        if (_userRepository is not null && user is null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));

        var tenantId = user?.TenantId ?? _currentUser.TenantId;
        var pat = await _sovereignRepository.GetPersonalAccessTokenByIdAsync(patId, ct);
        if (pat is null || pat.UserId != userId || pat.TenantId != tenantId)
            return Error.NotFound(ErrorCodes.NotFound, "Personal Access Token not found.");

        var expectedRowVersion = p.RowVersion ?? request.RowVersion;
        if (
            expectedRowVersion is { Length: > 0 }
            && !AccountConcurrencyHelper.MatchesVersion(pat.RowVersion, expectedRowVersion)
        )
        {
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "CONFLICT: This Personal Access Token was modified by another session. Refresh and retry."
            );
        }

        if (pat.IsRevoked)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Cannot modify a revoked Personal Access Token; create a new token instead."
            );
        }

        if (
            tenantId is Guid tid
            && tid != Guid.Empty
            && _featureChecker is not null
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

        var capability = await AccountScopePolicyHelper.ResolveCallerCapabilitiesAsync(
            user,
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

        var existingScopes = AccountScopePolicyHelper.ParseStringListJson(pat.ScopesJson);
        var requestedScopes = p.Scopes ?? existingScopes;
        if (
            !AccountScopePolicyHelper.TryValidateRequestedPermissions(
                requestedScopes,
                capability,
                defaultToReadOnlyWhenNull: false,
                out var validatedScopes,
                out var scopeError
            )
        )
        {
            return scopeError!;
        }

        // Extending an expired PAT adds one active credential. Editing an active one does not.
        await using var admission = new TenantCredentialAdmission(_unitOfWork);
        if (
            p.ExpiresInDays.HasValue
            && tenantId is Guid owner
            && owner != Guid.Empty
        )
        {
            var denial = await admission.CheckAdditionalAsync(
                owner,
                _featureChecker,
                _usage,
                _counters,
                ErrorCodes.QuotaExceeded,
                pat.ExpiresAtUtc,
                ct
            );
            if (denial is not null)
                return denial;
        }

        pat.Name = p.Name.Trim();
        pat.Description = string.IsNullOrWhiteSpace(p.Description) ? null : p.Description.Trim();
        pat.ScopesJson = JsonSerializer.Serialize(validatedScopes);
        pat.AllowedCidrsJson = p.AllowedCidrs is null
            ? pat.AllowedCidrsJson
            : (allowedCidrs.Count > 0 ? JsonSerializer.Serialize(allowedCidrs) : null);
        if (p.ExpiresInDays is int days)
            pat.ExpiresAtUtc = DateTime.UtcNow.AddDays(Math.Clamp(days, 1, 365));

        pat.AdvanceRowVersion();
        await _unitOfWork.SaveChangesAsync(ct);

        await _auditService.LogSecurityEventAsync(
            "Account.PersonalAccessTokenUpdated",
            JsonSerializer.Serialize(
                new
                {
                    UserId = userId,
                    PatId = pat.Id,
                    pat.Name,
                    Scopes = validatedScopes,
                    AllowedCidrsCount = allowedCidrs.Count,
                    pat.ExpiresAtUtc,
                }
            ),
            ct
        );

        var catalogByCode = capability.ScopeCatalog.ToDictionary(
            static item => item.Code,
            StringComparer.OrdinalIgnoreCase
        );

        return new AccountPersonalAccessTokenDto(
            request.EncryptedPatId,
            pat.Name,
            pat.TokenPrefix,
            validatedScopes,
            pat.CreatedAt,
            pat.ExpiresAtUtc,
            pat.LastUsedAtUtc,
            pat.LastUsedIp,
            AccountScopePolicyHelper.ParseStringListJson(pat.AllowedCidrsJson),
            Description: pat.Description,
            ScopeDetails: AccountScopePolicyHelper.ResolveScopeDetails(
                validatedScopes,
                catalogByCode
            ),
            RowVersion: pat.RowVersion
        );
    }
}
