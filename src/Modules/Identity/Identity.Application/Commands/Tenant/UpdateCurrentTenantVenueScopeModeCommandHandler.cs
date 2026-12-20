using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Tenant;

/// <summary>Handles <see cref="UpdateCurrentTenantVenueScopeModeCommand"/>.</summary>
public sealed class UpdateCurrentTenantVenueScopeModeCommandHandler
    : IRequestHandler<UpdateCurrentTenantVenueScopeModeCommand, Result<TenantVenueScopeModeDto>>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly IAuditService? _auditService;
    private readonly ICustomizationRepository? _customizationRepository;
    private readonly IHttpContextInfo? _httpContextInfo;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>Initializes a new instance of <see cref="UpdateCurrentTenantVenueScopeModeCommandHandler"/>.</summary>
    public UpdateCurrentTenantVenueScopeModeCommandHandler(
        ITenantRepository tenantRepository,
        ICurrentUser currentUser,
        IIdentityUnitOfWork unitOfWork,
        ILocalizer localizer,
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
        _auditService = auditService;
        _customizationRepository = customizationRepository;
        _httpContextInfo = httpContextInfo;
        _rlsElevation = rlsElevation;
    }

    /// <inheritdoc />
    public async Task<Result<TenantVenueScopeModeDto>> Handle(
        UpdateCurrentTenantVenueScopeModeCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.EffectiveTenantId is not Guid tenantId || tenantId == Guid.Empty)
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "An active tenant context is required to update venue scope mode."
            );
        }

        if (_currentUser.IsImpersonating)
        {
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                "Venue scope mode cannot be modified while impersonating another admin."
            );
        }

        if (
            !_currentUser.HasPermission("tenant_security_policy.update")
            || !_currentUser.CanAccessTenant(tenantId)
        )
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"] ?? "Forbidden");
        }

        if (
            request.VenueOperatorScopeMode is not VenueOperatorScopeMode mode
            || !Enum.IsDefined(mode)
        )
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "A valid VenueOperatorScopeMode value is required."
            );
        }

        var tenant = await _tenantRepository.GetByIdWithSettingsAsync(tenantId, ct);
        if (tenant == null || tenant.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));

        var patch = new TenantSecurityPolicyMutationHelper.SecurityPolicyPatch(
            PasswordMinLength: null,
            PasswordRequireUppercase: null,
            PasswordRequireNumber: null,
            PasswordRequireSpecial: null,
            PasswordRequireLowercase: null,
            PasswordHistoryCount: null,
            PasswordExpiryDays: null,
            CheckBreachedPasswords: null,
            LoginLockoutThreshold: null,
            LoginLockoutMinutes: null,
            Require2FA: null,
            IdentityProviderMode: null,
            AuthenticationMode: null,
            AllowOwnerBreakGlassLocalLogin: null,
            VenueOperatorScopeMode: mode,
            RowVersion: request.RowVersion
        );

        var persisted = await TenantSecurityPolicyMutationHelper.ApplyAndPersistAsync(
            tenantId,
            tenant,
            patch,
            _unitOfWork,
            _currentUser,
            _l,
            featureChecker: null,
            identityProviderRepository: null,
            _auditService,
            _customizationRepository,
            _httpContextInfo,
            _rlsElevation,
            ct,
            _tenantRepository
        );
        if (persisted.IsFailure)
            return persisted.Error;

        var savedMode = tenant.Settings?.VenueOperatorScopeMode ?? mode;
        return new TenantVenueScopeModeDto(savedMode, savedMode, tenant.Settings?.RowVersion);
    }
}
