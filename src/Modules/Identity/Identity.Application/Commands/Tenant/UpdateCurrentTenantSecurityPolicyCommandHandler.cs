using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Handles <see cref="UpdateCurrentTenantSecurityPolicyCommand"/> for the caller's active tenant.
/// Enforces <c>tenant_security_policy.update</c>, optimistic concurrency via <c>RowVersion</c>,
/// <c>Identity.2FA.Enabled</c> entitlement checks, and active SSO provider checks for <c>SsoOnly</c>.
/// </summary>
public sealed class UpdateCurrentTenantSecurityPolicyCommandHandler
    : IRequestHandler<UpdateCurrentTenantSecurityPolicyCommand, Result>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly IFeatureChecker? _featureChecker;
    private readonly IIdentityProviderRepository? _identityProviderRepository;
    private readonly IAuditService? _auditService;
    private readonly ICustomizationRepository? _customizationRepository;
    private readonly IHttpContextInfo? _httpContextInfo;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>
    /// Initializes a new instance of <see cref="UpdateCurrentTenantSecurityPolicyCommandHandler"/>.
    /// </summary>
    public UpdateCurrentTenantSecurityPolicyCommandHandler(
        ITenantRepository tenantRepository,
        ICurrentUser currentUser,
        IIdentityUnitOfWork unitOfWork,
        ILocalizer localizer,
        IFeatureChecker? featureChecker = null,
        IIdentityProviderRepository? identityProviderRepository = null,
        IAuditService? auditService = null,
        ICustomizationRepository? customizationRepository = null,
        IHttpContextInfo? httpContextInfo = null,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _tenantRepository = tenantRepository;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _featureChecker = featureChecker;
        _identityProviderRepository = identityProviderRepository;
        _auditService = auditService;
        _customizationRepository = customizationRepository;
        _httpContextInfo = httpContextInfo;
        _rlsElevation = rlsElevation;
    }

    /// <summary>
    /// Applies security policy changes to the active tenant's <c>TenantSettings</c> row.
    /// </summary>
    public async Task<Result> Handle(
        UpdateCurrentTenantSecurityPolicyCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.EffectiveTenantId is not Guid tenantId || tenantId == Guid.Empty)
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "An active tenant context is required to update tenant security policies."
            );
        }

        if (
            !_currentUser.HasPermission("tenant_security_policy.update")
            || !_currentUser.CanAccessTenant(tenantId)
        )
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"] ?? "Forbidden");
        }

        var tenant = await _tenantRepository.GetByIdWithSettingsAsync(tenantId, ct);
        if (tenant == null || tenant.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        var patch = new TenantSecurityPolicyMutationHelper.SecurityPolicyPatch(
            request.PasswordMinLength,
            request.PasswordRequireUppercase,
            request.PasswordRequireNumber,
            request.PasswordRequireSpecial,
            request.PasswordRequireLowercase,
            request.PasswordHistoryCount,
            request.PasswordExpiryDays,
            request.CheckBreachedPasswords,
            request.LoginLockoutThreshold,
            request.LoginLockoutMinutes,
            request.Require2FA,
            request.IdentityProviderMode,
            request.AuthenticationMode,
            request.AllowOwnerBreakGlassLocalLogin,
            request.VenueOperatorScopeMode,
            request.RowVersion
        );

        return await TenantSecurityPolicyMutationHelper.ApplyAndPersistAsync(
            tenantId,
            tenant,
            patch,
            _unitOfWork,
            _currentUser,
            _l,
            _featureChecker,
            _identityProviderRepository,
            _auditService,
            _customizationRepository,
            _httpContextInfo,
            _rlsElevation,
            ct,
            _tenantRepository
        );
    }
}
