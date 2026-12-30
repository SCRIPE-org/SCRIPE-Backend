using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Settings;
using Identity.Application.Abstractions;
using Identity.Application.Common;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Handler for <see cref="CreateTenantCommand"/>.
/// Implements a multi-step Saga pattern:
///   1. Identity: Create Tenant + TenantSettings + 2 Roles + Operational user (no permissions yet)
///   2. Entitlements: Assign edition via AssignEditionCommand
///     → creates TenantSubscription → publishes SubscriptionChangedEvent
///     → Identity.SubscriptionChangedEventHandler syncs permissions from edition features
///     → SyncSuperUserRolePermissionsAsync populates the super user role
/// Permissions come EXCLUSIVELY from the edition's features — no manual AvailablePermissionIds.
/// </summary>
public sealed partial class CreateTenantCommandHandler
    : IRequestHandler<CreateTenantCommand, Result<CreateTenantResult>>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IUserRepository _userRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ITenantQuotaService _quotaService;
    private readonly IDataScopeService _dataScopeService;
    private readonly IFeatureChecker _featureChecker;
    private readonly IEmailQueue _emailQueue;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly TenancySettings _tenancySettings;
    private readonly ITenantUrlResolver _urlResolver;
    private readonly IAuditService _auditService;
    private readonly ILogger<CreateTenantCommandHandler> _logger;
    private readonly ISetupAccountCustomFieldService? _customFieldService;
    private readonly ITenantCryptographicProvisioner? _cryptoProvisioner;
    private readonly ITenantSubscriptionManager? _subscriptionManager;
    private readonly ISender? _mediator;
    private readonly IConfiguration? _configuration;
    private readonly ITenantDomainRepository? _tenantDomainRepository;
    private readonly IStaticNavigationCatalogInvalidator? _catalogInvalidator;

    /// <summary>
    /// Initializes a new instance of <see cref="CreateTenantCommandHandler"/>.
    /// </summary>
    public CreateTenantCommandHandler(
        ITenantRepository tenantRepository,
        IRoleRepository roleRepository,
        IUserRepository userRepository,
        IIdEncryptionService idEncryption,
        IPasswordHasher passwordHasher,
        IIdentityUnitOfWork unitOfWork,
        ITenantQuotaService quotaService,
        IDataScopeService dataScopeService,
        IFeatureChecker featureChecker,
        IEmailQueue emailQueue,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IOptions<TenancySettings> tenancySettings,
        ITenantUrlResolver urlResolver,
        IAuditService auditService,
        ILogger<CreateTenantCommandHandler> logger,
        ISetupAccountCustomFieldService? customFieldService = null,
        ITenantCryptographicProvisioner? cryptoProvisioner = null,
        ITenantSubscriptionManager? subscriptionManager = null,
        ISender? mediator = null,
        IConfiguration? configuration = null,
        ITenantDomainRepository? tenantDomainRepository = null,
        IStaticNavigationCatalogInvalidator? catalogInvalidator = null
    )
    {
        _tenantRepository = tenantRepository;
        _roleRepository = roleRepository;
        _userRepository = userRepository;
        _idEncryption = idEncryption;
        _passwordHasher = passwordHasher;
        _unitOfWork = unitOfWork;
        _quotaService = quotaService;
        _dataScopeService = dataScopeService;
        _featureChecker = featureChecker;
        _emailQueue = emailQueue;
        _currentUser = currentUser;
        _l = localizer;
        _tenancySettings = tenancySettings.Value;
        _urlResolver = urlResolver;
        _auditService = auditService;
        _logger = logger;
        _customFieldService = customFieldService;
        _cryptoProvisioner = cryptoProvisioner;
        _subscriptionManager = subscriptionManager;
        _mediator = mediator;
        _configuration = configuration;
        _tenantDomainRepository = tenantDomainRepository;
        _catalogInvalidator = catalogInvalidator;
    }

    /// <summary>
    /// Handles tenant provisioning, parent hierarchy validation, initial roles/user creation,
    /// edition assignment, cryptographic key setup, and setup-email dispatch.
    /// </summary>
    public async Task<Result<CreateTenantResult>> Handle(
        CreateTenantCommand request,
        CancellationToken ct
    )
    {
        if (!_currentUser.HasPermission("tenants.create"))
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]);
        }

        var normalizedSubdomain = ReservedSubdomainPolicy.Normalize(request.Code);
        var normalizedCode = normalizedSubdomain.ToUpperInvariant();

        if (!ReservedSubdomainPolicy.IsValidFormat(normalizedSubdomain, maxLength: 63))
        {
            return Error.Validation(ErrorCodes.InvalidFormat, _l["signup.subdomainInvalidFormat"]);
        }

        if (ReservedSubdomainPolicy.IsReserved(normalizedSubdomain, _configuration))
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["tenant.reservedCode", new { code = normalizedCode }]
            );
        }

        var tenant = new Identity.Domain.Entities.Tenant
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            Code = normalizedCode,
            Description = request.Description,
            Address = request.Address,
            CountryCode = request.CountryCode?.ToUpperInvariant(),
            TimeZone = request.TimeZone,
            IsActive = true,
            HierarchyLevel = 0,
            HierarchyPath = "/",
        };

        var parentResolution = await ResolveParentHierarchyAsync(request, tenant, ct);
        if (parentResolution.IsFailure)
        {
            return parentResolution.Error;
        }

        if (await _tenantRepository.CodeExistsAsync(normalizedCode, null, ct))
        {
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("tenant"));
        }

        if (
            _tenantDomainRepository is not null
            && await _tenantDomainRepository.DomainExistsAsync(
                $"{normalizedSubdomain}.{_tenancySettings.PlatformDomain}",
                ct: ct
            )
        )
        {
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("tenant"));
        }

        var resolvedParentId = parentResolution.Value;
        var rawToken = GenerateSecureToken();
        var tokenHash = HashToken(rawToken);
        var tokenExpiry = DateTime.UtcNow.AddHours(24);
        var operationalUsername = ResolveOperationalUsername(request, normalizedSubdomain);

        var persistResult = await PersistTenantGraphAsync(
            request,
            tenant,
            resolvedParentId,
            operationalUsername,
            tokenHash,
            tokenExpiry,
            ct
        );
        if (persistResult.IsFailure)
        {
            return persistResult.Error;
        }

        _catalogInvalidator?.InvalidateTenantActivity();

        return await ExecutePostCommitStepsAsync(
            request,
            tenant,
            resolvedParentId,
            persistResult.Value,
            operationalUsername,
            rawToken,
            ct
        );
    }

    private async Task<Result<Guid?>> ResolveParentHierarchyAsync(
        CreateTenantCommand request,
        Identity.Domain.Entities.Tenant tenant,
        CancellationToken ct
    )
    {
        Guid? resolvedParentId = null;

        if (!string.IsNullOrEmpty(request.ParentTenantId))
        {
            resolvedParentId = _idEncryption.TryDecrypt(request.ParentTenantId);
            if (resolvedParentId is null || resolvedParentId == Guid.Empty)
            {
                return Error.NotFound(ErrorCodes.InvalidId, _l.NotFound("tenant"));
            }
        }
        else if (_currentUser.ClaimTenantId.HasValue)
        {
            // Tenant user creating without parent defaults to their HOME tenant,
            // not the drilled-down context tenant.
            resolvedParentId = _currentUser.ClaimTenantId.Value;
        }

        if (resolvedParentId.HasValue)
        {
            if (!_currentUser.CanAccessTenant(resolvedParentId.Value))
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
            }

            var parent = await _tenantRepository.GetByIdAsync(resolvedParentId.Value, ct);
            if (parent == null)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
            }

            var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
                "tenants.create",
                ct
            );
            if (accessibleTenantIds != null && !accessibleTenantIds.Contains(parent.Id))
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
            }

            tenant.ParentTenantId = resolvedParentId.Value;
            tenant.HierarchyLevel = parent.HierarchyLevel + 1;
            tenant.HierarchyPath = $"{parent.HierarchyPath}{parent.Id}/";

            var maxDepth = await _featureChecker.GetLimitAsync(
                resolvedParentId.Value,
                "Tenancy.MaxDepth",
                ct
            );
            if (maxDepth != -1 && tenant.HierarchyLevel > maxDepth)
            {
                return Error.Validation(
                    ErrorCodes.QuotaExceeded,
                    _l[
                        "quota.maxHierarchyDepth",
                        new { current = tenant.HierarchyLevel, max = maxDepth }
                    ]
                );
            }
        }
        else if (!_currentUser.CanAccessTenant(null))
        {
            // Creating a root tenant is a platform operation; unrestricted data scope alone is insufficient.
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]);
        }

        return resolvedParentId;
    }
}
