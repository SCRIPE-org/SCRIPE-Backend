using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Authoritative, policy-driven session and JWT issuer unifying all operator and end-user
/// authentication channels under <see cref="ISecurityPolicyService"/>, <see cref="HybridMfaPolicy"/>,
/// and deterministic <see cref="RefreshToken"/> lifetime and concurrency enforcement.
/// </summary>
public sealed partial class SessionIssuerService : ISessionIssuerService
{
    private readonly IUserRepository _userRepository;
    private readonly ICustomerAccountRepository _customerAccountRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IUserPasskeyRepository _userPasskeyRepository;
    private readonly IJwtService _jwtService;
    private readonly IUserSecurityService _userSecurityService;
    private readonly IUserPermissionCache _permissionCache;
    private readonly ISecurityPolicyService _securityPolicyService;
    private readonly ITwoFactorPendingTicketService _twoFactorTickets;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;
    private readonly ILogger<SessionIssuerService> _logger;
    private readonly ISubscriptionStatusProvider? _subscriptionStatusProvider;
    private readonly IAccountRevocationCache? _accountRevocationCache;

    /// <summary>
    /// Initializes a new instance of <see cref="SessionIssuerService"/>.
    /// </summary>
    public SessionIssuerService(
        IUserRepository userRepository,
        ICustomerAccountRepository customerAccountRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IUserPasskeyRepository userPasskeyRepository,
        IJwtService jwtService,
        IUserSecurityService userSecurityService,
        IUserPermissionCache permissionCache,
        ISecurityPolicyService securityPolicyService,
        ITwoFactorPendingTicketService twoFactorTickets,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        IMapper mapper,
        ILocalizer localizer,
        ILogger<SessionIssuerService> logger,
        ISubscriptionStatusProvider? subscriptionStatusProvider = null,
        IAccountRevocationCache? accountRevocationCache = null
    )
    {
        _userRepository = userRepository;
        _customerAccountRepository = customerAccountRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _userPasskeyRepository = userPasskeyRepository;
        _jwtService = jwtService;
        _userSecurityService = userSecurityService;
        _permissionCache = permissionCache;
        _securityPolicyService = securityPolicyService;
        _twoFactorTickets = twoFactorTickets;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _mapper = mapper;
        _l = localizer;
        _logger = logger;
        _subscriptionStatusProvider = subscriptionStatusProvider;
        _accountRevocationCache = accountRevocationCache;
    }

    private static IDisposable BeginPreAuthScope(string operation) =>
        RlsElevationScope.BeginAmbient(RlsElevationReason.PreAuthLookup, operation);
}
