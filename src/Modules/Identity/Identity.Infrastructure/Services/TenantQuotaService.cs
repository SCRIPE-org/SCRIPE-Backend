using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Enforces tenant quota limits using dual-source resolution (<see cref="IFeatureChecker"/>
/// edition limits with fallback to <see cref="Identity.Domain.Entities.TenantSettings"/>) and integrates cached
/// pooled quota counters via <see cref="IQuotaCounterService"/>.
/// </summary>
public partial class TenantQuotaService : ITenantQuotaService
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IUserGroupRepository _userGroupRepository;
    private readonly IIdentityProviderRepository _identityProviderRepository;
    private readonly IOAuthApplicationRepository _oauthAppRepository;
    private readonly ICustomerAccountRepository _customerAccountRepository;
    private readonly IFeatureChecker _featureChecker;
    private readonly IQuotaCounterService _quotaCounterService;
    private readonly IMemoryCache _cache;
    private readonly ILocalizer _l;
    private readonly ICacheService? _distributedCache;
    private readonly ILogger<TenantQuotaService>? _logger;

    private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Initializes a new instance of the <see cref="TenantQuotaService"/> class.
    /// </summary>
    public TenantQuotaService(
        ITenantRepository tenantRepository,
        IAdminRepository adminRepository,
        IRoleRepository roleRepository,
        IUserGroupRepository userGroupRepository,
        IIdentityProviderRepository identityProviderRepository,
        IOAuthApplicationRepository oauthAppRepository,
        ICustomerAccountRepository customerAccountRepository,
        IFeatureChecker featureChecker,
        IQuotaCounterService quotaCounterService,
        IMemoryCache cache,
        ILocalizer localizer,
        ICacheService? distributedCache = null,
        ILogger<TenantQuotaService>? logger = null
    )
    {
        _tenantRepository = tenantRepository;
        _adminRepository = adminRepository;
        _roleRepository = roleRepository;
        _userGroupRepository = userGroupRepository;
        _identityProviderRepository = identityProviderRepository;
        _oauthAppRepository = oauthAppRepository;
        _customerAccountRepository = customerAccountRepository;
        _featureChecker = featureChecker;
        _quotaCounterService = quotaCounterService;
        _cache = cache;
        _l = localizer;
        _distributedCache = distributedCache;
        _logger = logger;
    }

    /// <inheritdoc />
    public Task<Result> CanCreateAdminAsync(Guid tenantId, CancellationToken ct = default) =>
        CheckQuotaAsync(
            tenantId,
            "Identity.Admins.MaxPerTenant",
            s => s?.MaxAdmins ?? -1,
            token => _adminRepository.CountByTenantIdAsync(tenantId, token),
            _l.Entity("admin"),
            ct
        );

    /// <inheritdoc />
    public Task<Result> CanCreateCustomerAccountAsync(
        Guid tenantId,
        CancellationToken ct = default
    ) =>
        CheckQuotaAsync(
            tenantId,
            "Identity.CustomerAccounts.MaxPerTenant",
            _ => -1,
            token =>
                _customerAccountRepository.CountAsync(
                    u => u.TenantId == tenantId && !u.IsDeleted,
                    token
                ),
            _l.Entity("customerAccount"),
            ct
        );

    /// <inheritdoc />
    public Task<Result> CanCreateRoleAsync(Guid tenantId, CancellationToken ct = default) =>
        CheckQuotaAsync(
            tenantId,
            "Identity.Roles.MaxPerTenant",
            s => s?.MaxRoles ?? -1,
            token => _roleRepository.CountByTenantIdAsync(tenantId, token),
            _l.Entity("role"),
            ct
        );

    /// <inheritdoc />
    public Task<Result> CanCreateSubTenantAsync(
        Guid parentTenantId,
        CancellationToken ct = default
    ) =>
        CheckQuotaAsync(
            parentTenantId,
            "Tenancy.MaxDirectChildren",
            s => s?.MaxSubTenants ?? -1,
            token => _tenantRepository.CountChildrenAsync(parentTenantId, token),
            _l.Entity("subTenant"),
            ct
        );

    /// <inheritdoc />
    public Task<Result> CanCreateUserGroupAsync(Guid tenantId, CancellationToken ct = default) =>
        CheckQuotaAsync(
            tenantId,
            "Identity.UserGroups.MaxPerTenant",
            _ => -1,
            token => _userGroupRepository.CountByTenantIdAsync(tenantId, token),
            _l.Entity("userGroup"),
            ct
        );

    /// <inheritdoc />
    public Task<Result> CanCreateIdentityProviderAsync(
        Guid tenantId,
        CancellationToken ct = default
    ) =>
        CheckQuotaAsync(
            tenantId,
            "Identity.IdentityProviders.MaxPerTenant",
            _ => -1,
            token => _identityProviderRepository.CountByTenantIdAsync(tenantId, token),
            "Identity Provider",
            ct
        );

    /// <inheritdoc />
    public Task<Result> CanCreateOAuthApplicationAsync(
        Guid tenantId,
        CancellationToken ct = default
    ) =>
        CheckQuotaAsync(
            tenantId,
            "Identity.OAuthApps.MaxPerTenant",
            _ => -1,
            token => _oauthAppRepository.CountByTenantIdAsync(tenantId, token),
            "OAuth App",
            ct
        );
}
