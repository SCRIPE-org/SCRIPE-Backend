using System.Security.Cryptography;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.ReferenceData;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Account;
using Identity.Application.DTOs.User;
using Identity.Application.Services;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Query handler for <see cref="GetAccountPlanQuery"/>.
/// Adaptive for Platform Users ("Platform Sovereign Tier — Unrestricted System Access")
/// vs. Tenant Users (real Edition, contract status, 3-state Capabilities matrix, and Live Quotas).
/// </summary>
public sealed partial class GetAccountPlanQueryHandler
    : IRequestHandler<GetAccountPlanQuery, Result<AccountPlanDto>>
{
    private readonly ICurrentUser _currentUser;
    private readonly IUserRepository _userRepository;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;
    private readonly IFeatureChecker? _featureChecker;
    private readonly IAccountPrincipalContextResolver? _principalResolver;
    private readonly IIdEncryptionService? _idEncryption;
    private readonly ISubscriptionStatusProvider? _subscriptionStatusProvider;
    private readonly IQuotaCounterService? _quotaCounterService;
    private readonly TenantCredentialUsage? _credentialUsage;
    private readonly IBranchOperationsReader? _branchReader;
    private readonly IOperationalScopeAccessResolver? _scopeAccessResolver;

    /// <summary>
    /// Initializes a new instance of <see cref="GetAccountPlanQueryHandler"/>.
    /// </summary>
    public GetAccountPlanQueryHandler(
        ICurrentUser currentUser,
        IUserRepository userRepository,
        ISovereignAccountRepository sovereignRepository,
        IMapper mapper,
        ILocalizer localizer,
        IFeatureChecker? featureChecker = null,
        IAccountPrincipalContextResolver? principalResolver = null,
        IIdEncryptionService? idEncryption = null,
        ISubscriptionStatusProvider? subscriptionStatusProvider = null,
        IQuotaCounterService? quotaCounterService = null,
        IBranchOperationsReader? branchReader = null,
        IOperationalScopeAccessResolver? scopeAccessResolver = null,
        TenantCredentialUsage? credentialUsage = null
    )
    {
        _currentUser = currentUser;
        _userRepository = userRepository;
        _sovereignRepository = sovereignRepository;
        _mapper = mapper;
        _l = localizer;
        _featureChecker = featureChecker;
        _principalResolver = principalResolver;
        _idEncryption = idEncryption;
        _subscriptionStatusProvider = subscriptionStatusProvider;
        _quotaCounterService = quotaCounterService;
        _credentialUsage = credentialUsage;
        _branchReader = branchReader;
        _scopeAccessResolver = scopeAccessResolver;
    }

    /// <summary>
    /// Returns the operator's subscription plan, capability matrix, and quota gauges without mutating persistence.
    /// </summary>
    public async Task<Result<AccountPlanDto>> Handle(
        GetAccountPlanQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is not Guid userId)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);

        var user = await _userRepository.GetWithRolesAsync(userId, ct);
        if (user is null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));

        var mapped = _mapper.Map<UserResponse>(user);
        var isScoped = AccountPrincipalContextResolver.IsScopedSession(_currentUser);
        var isSuperUser = user.IsSuperUser && !isScoped;
        var effectivePermissions = isScoped
            ? _currentUser.Permissions.Distinct(StringComparer.OrdinalIgnoreCase).ToArray()
            : mapped?.Permissions
            ?? user
                .UserRoles.Where(ar =>
                    ar.IsActive && !ar.IsDeleted && ar.Role is not null && !ar.Role.IsDeleted
                )
                .SelectMany(ar => ar.Role?.RolePermissions ?? [])
                .Select(rp => rp.Permission?.PermissionCode)
                .Where(static code => !string.IsNullOrWhiteSpace(code))
                .Select(static code => code!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
        var secProfile = await _sovereignRepository.GetSecurityProfileReadOnlyAsync(userId, ct);

        var usage = await _sovereignRepository.GetResourceUsageCountsAsync(
            userId,
            user.TenantId,
            ct
        ) ?? new TenantResourceUsageCounts(0, 0, 0, 0);

        var isPlatformSovereign = user.TenantId is null || user.TenantId == Guid.Empty;
        AccountPrincipalContextDto? principalContext = null;
        if (_principalResolver is not null)
        {
            principalContext = await _principalResolver.ResolveAsync(user, ct);
        }
        else if (_idEncryption is not null)
        {
            principalContext = await new AccountPrincipalContextResolver(
                _sovereignRepository,
                _idEncryption,
                _currentUser,
                _branchReader,
                _scopeAccessResolver
            ).ResolveAsync(user, ct);
        }

        string? subscriptionStatus = isPlatformSovereign ? "PlatformControlPlane" : "Active";
        string editionId = isPlatformSovereign
            ? "platform-sovereign"
            : (user.Tenant?.EditionName ?? "unassigned");

        if (
            !isPlatformSovereign
            && user.TenantId.HasValue
            && _subscriptionStatusProvider is not null
        )
        {
            var subInfo = await _subscriptionStatusProvider.GetTenantSubscriptionInfoAsync(
                user.TenantId.Value,
                ct
            );
            if (subInfo is not null)
            {
                if (!string.IsNullOrWhiteSpace(subInfo.EditionName))
                    editionId = subInfo.EditionName;
                if (!string.IsNullOrWhiteSpace(subInfo.Status))
                    subscriptionStatus = subInfo.Status;
            }
        }

        var editionDisplayName = isPlatformSovereign
            ? "Platform Sovereign Control Plane"
            : FormatEditionName(editionId);

        var tierTagline = isPlatformSovereign
            ? "Global Multi-Tenant Control Plane with standing root authority outside commercial tenant plans."
            : "Multi-Workspace B2B Enterprise Subscription governing enabled modules, seat allocations, and API quotas.";

        var renewsAtUtc = user.Tenant?.EditionEndDate ?? DateTime.UtcNow.Date;
        var daysRemaining = isPlatformSovereign
            ? 0
            : Math.Max(0, (int)Math.Ceiling((renewsAtUtc - DateTime.UtcNow).TotalDays));

        string? supportPin = null;
        DateTime? supportPinExpiresAtUtc = null;
        if (!isPlatformSovereign)
        {
            var rawPin = secProfile?.SupportVerificationPin;
            if (
                !string.IsNullOrWhiteSpace(rawPin)
                && !string.Equals(rawPin, "842-910", StringComparison.Ordinal)
            )
            {
                supportPin = rawPin;
                supportPinExpiresAtUtc = secProfile?.SupportPinExpiresAtUtc
                    ?? DateTime.UtcNow.AddMinutes(15);
            }
            else
            {
                var pin = RandomNumberGenerator.GetInt32(100000, 1000000);
                supportPin = $"{pin / 1000:000}-{pin % 1000:000}";
                supportPinExpiresAtUtc = DateTime.UtcNow.AddMinutes(15);
            }
        }

        var assignedSeatType = isPlatformSovereign
            ? "Platform Sovereign Root Seat"
            : (
                isSuperUser
                    ? "Enterprise Executive & Tenant Owner Seat"
                    : "Operations Operator Seat"
            );

        var slaTierLabel = isPlatformSovereign
            ? "99.999% Sovereign Mission-Critical SLA (< 15m Response)"
            : "99.95% Enterprise Priority SLA (< 1h Response)";

        var capabilities = await BuildThreeStateCapabilitiesAsync(
            isPlatformSovereign && !isScoped,
            isSuperUser,
            _currentUser.IsMembershipContext ? _currentUser.EffectiveTenantId : user.TenantId,
            effectivePermissions,
            ct
        );

        var quotas = await BuildQuotasAsync(
            userId,
            user.TenantId,
            isPlatformSovereign,
            usage,
            ct
        );

        return new AccountPlanDto(
            isPlatformSovereign,
            editionId,
            editionDisplayName,
            tierTagline,
            subscriptionStatus,
            renewsAtUtc,
            daysRemaining,
            assignedSeatType,
            slaTierLabel,
            supportPin,
            supportPinExpiresAtUtc,
            capabilities,
            quotas,
            principalContext
        );
    }

    private async Task<bool> IsModuleFeatureEnabledAsync(
        Guid? tenantId,
        bool isPlatformSovereign,
        string featureName,
        CancellationToken ct
    )
    {
        if (
            isPlatformSovereign
            || _featureChecker is null
            || tenantId is not Guid tid
            || tid == Guid.Empty
        )
            return true;

        return await _featureChecker.IsEnabledAsync(tid, featureName, ct);
    }

    private static string FormatEditionName(string editionId) =>
        editionId.ToLowerInvariant() switch
        {
            "sports-starter" => "SCRIPE Club Starter",
            "sports-pro" or "sports-professional" => "SCRIPE Club Pro",
            "sports-ultra" => "SCRIPE Arena Ultra",
            "sports-enterprise" => "SCRIPE Enterprise Stadium",
            "enterprise-core" => "SCRIPE Enterprise Core",
            "enterprise-commerce" => "SCRIPE Enterprise Commerce",
            var id when id == InternalTenantConstants.ScripeInternalEditionName =>
                "SCRIPE Internal",
            _ => $"SCRIPE {editionId}",
        };
}
