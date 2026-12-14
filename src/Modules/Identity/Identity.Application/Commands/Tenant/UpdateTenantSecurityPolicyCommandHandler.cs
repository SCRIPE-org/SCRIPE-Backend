using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Handles <see cref="UpdateTenantSecurityPolicyCommand"/> for a target tenant addressed by ID.
/// Enforces <c>tenant_security_policy.update</c>, tenant access/data scope, <c>RowVersion</c>
/// optimistic concurrency, <c>Identity.2FA.Enabled</c>, and <c>SsoOnly</c> provider validation.
/// </summary>
public sealed class UpdateTenantSecurityPolicyCommandHandler
    : IRequestHandler<UpdateTenantSecurityPolicyCommand, Result>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IDataScopeService _dataScopeService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IFeatureChecker? _featureChecker;
    private readonly IIdentityProviderRepository? _identityProviderRepository;
    private readonly IAuditService? _auditService;

    /// <summary>
    /// Initializes a new instance of <see cref="UpdateTenantSecurityPolicyCommandHandler"/>.
    /// </summary>
    public UpdateTenantSecurityPolicyCommandHandler(
        ITenantRepository tenantRepository,
        IDataScopeService dataScopeService,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IFeatureChecker? featureChecker = null,
        IIdentityProviderRepository? identityProviderRepository = null,
        IAuditService? auditService = null
    )
    {
        _tenantRepository = tenantRepository;
        _dataScopeService = dataScopeService;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
        _featureChecker = featureChecker;
        _identityProviderRepository = identityProviderRepository;
        _auditService = auditService;
    }

    /// <summary>
    /// Applies security policy changes to the target tenant's <c>TenantSettings</c> row.
    /// </summary>
    public async Task<Result> Handle(
        UpdateTenantSecurityPolicyCommand request,
        CancellationToken ct
    )
    {
        if (request.TenantId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("tenant") }]
            );
        }

        if (!_currentUser.HasPermission("tenant_security_policy.update"))
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"] ?? "Forbidden");
        }

        if (!_currentUser.CanAccessTenant(request.TenantId))
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "tenant_security_policy.update",
            ct
        );
        if (accessibleTenantIds != null && !accessibleTenantIds.Contains(request.TenantId))
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        if (
            !_currentUser.IsSystemProtectedAdmin
            && !_currentUser.EffectiveTenantId.HasValue
            && accessibleTenantIds == null
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        var tenant = await _tenantRepository.GetByIdWithSettingsAsync(request.TenantId, ct);
        if (tenant?.Settings == null)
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
            request.TenantId,
            tenant,
            patch,
            _tenantRepository,
            _unitOfWork,
            _currentUser,
            _l,
            _featureChecker,
            _identityProviderRepository,
            _auditService,
            ct
        );
    }
}
