using System.Diagnostics;
using System.Linq;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Options;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using AdminEntity = Identity.Domain.Entities.Admin;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for admin login command.
/// Generates a lean JWT token and primes the server-side permission cache.
///
/// MULTI-WORKSPACE FLOW:
///   Case A — Tenant-scoped login (tenantId provided in request):
///     Strict domain isolation. Only the admin belonging to that exact tenant is found.
///
///   Case A' — Platform admin explicit selection (IsPlatformAdmin = true):
///     User chose the Platform Administration workspace from the picker.
///     Lookup by identifier with TenantId = null → authenticates as platform admin.
///     Prevents the workspace picker infinite loop.
///
///   Case B — Platform login (no tenantId, not isPlatformAdmin):
///   Case B — Credentials-first discovery (no tenantId provided):
///     Finds all workspaces for the given identifier (email or username).
///     If multiple workspaces exist, validates password against all and returns
///     a workspace selection list for the user to choose from.
///     If only one exists, authenticates directly.
/// </summary>
public sealed partial class AdminLoginCommandHandler
    : IRequestHandler<AdminLoginCommand, Result<TokenResponse>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IJwtService _jwtService;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAdminSecurityService _adminSecurityService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecurityOptions _securityOptions;
    private readonly IAuditService _auditService;
    private readonly ISubscriptionStatusProvider _subscriptionStatusProvider;
    private readonly ITenantPasswordValidator _tenantPasswordValidator;
    private readonly ILocalizer _l;
    private readonly IMapper _mapper;
    private readonly ILogger<AdminLoginCommandHandler> _logger;
    private readonly IEmailSender _emailSender;
    private readonly IAccountSetupService _accountSetupService;
    private readonly ISessionIssuerService? _sessionIssuerService;
    private readonly ISecurityPolicyService? _securityPolicyService;
    private readonly ITwoFactorPendingTicketService? _twoFactorTickets;
    private readonly ITenantRepository? _tenantRepository;
    private readonly IAuthOriginPolicyEvaluator? _authOriginPolicyEvaluator;

    /// <summary>
    /// Initializes a new instance of the <see cref="AdminLoginCommandHandler"/> class.
    /// </summary>
    public AdminLoginCommandHandler(
        IAdminRepository adminRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IJwtService jwtService,
        IPasswordHasher passwordHasher,
        IIdentityUnitOfWork unitOfWork,
        IAdminSecurityService adminSecurityService,
        IAdminPermissionCache permissionCache,
        IIdEncryptionService idEncryption,
        IOptions<SecurityOptions> securityOptions,
        IAuditService auditService,
        ISubscriptionStatusProvider subscriptionStatusProvider,
        ITenantPasswordValidator tenantPasswordValidator,
        IWorkspaceRepository workspaceRepository,
        IMenuItemRepository menuItemRepository,
        IRoleMenuItemRepository roleMenuItemRepository,
        ILocalizer localizer,
        IMapper mapper,
        ILogger<AdminLoginCommandHandler> logger,
        IEmailSender emailSender,
        IAccountSetupService accountSetupService,
        ISessionIssuerService? sessionIssuerService = null,
        ISecurityPolicyService? securityPolicyService = null,
        ITwoFactorPendingTicketService? twoFactorTickets = null,
        ITenantRepository? tenantRepository = null,
        IAuthOriginPolicyEvaluator? authOriginPolicyEvaluator = null
    )
    {
        _adminRepository = adminRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _jwtService = jwtService;
        _passwordHasher = passwordHasher;
        _unitOfWork = unitOfWork;
        _adminSecurityService = adminSecurityService;
        _permissionCache = permissionCache;
        _idEncryption = idEncryption;
        _securityOptions = securityOptions.Value;
        _auditService = auditService;
        _subscriptionStatusProvider = subscriptionStatusProvider;
        _tenantPasswordValidator = tenantPasswordValidator;
        _ = workspaceRepository;
        _ = menuItemRepository;
        _ = roleMenuItemRepository;
        _l = localizer;
        _mapper = mapper;
        _logger = logger;
        _emailSender = emailSender;
        _accountSetupService = accountSetupService;
        _sessionIssuerService = sessionIssuerService;
        _securityPolicyService = securityPolicyService;
        _twoFactorTickets = twoFactorTickets;
        _tenantRepository = tenantRepository;
        _authOriginPolicyEvaluator = authOriginPolicyEvaluator;
    }

    /// <summary>
    /// Handles the admin login operation.
    /// </summary>
    public async Task<Result<TokenResponse>> Handle(AdminLoginCommand request, CancellationToken ct)
    {
        var totalSw = Stopwatch.StartNew();
        var sw = new Stopwatch();

        Guid? requestedTenantId = null;
        if (!string.IsNullOrWhiteSpace(request.TenantId))
        {
            requestedTenantId = _idEncryption.TryDecrypt(request.TenantId);
            if (!requestedTenantId.HasValue)
            {
                return Error.Validation(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = _l.Entity("tenant") }]
                );
            }

            if (requestedTenantId == Guid.Empty)
                requestedTenantId = null;
        }

        // ─── CASE A': Platform admin explicit selection ─────────────────────────────
        // User chose the Platform Administration workspace from the multi-workspace picker.
        // Authenticate directly against platform (TenantId = null), bypassing CASE B.
        // This prevents the workspace picker infinite loop caused by tenantId=null
        // being misinterpreted as a new discovery request.
        if (request.IsPlatformAdmin && !requestedTenantId.HasValue)
        {
            sw.Start();
            var platformAdmin = await _adminRepository.GetByIdentifierForLoginAsync(
                request.Identifier,
                null,
                ct
            );
            sw.Stop();

            if (platformAdmin == null)
            {
                if (_authOriginPolicyEvaluator is not null)
                {
                    var originErr = await _authOriginPolicyEvaluator.ValidateAdminLoginOriginAsync(
                        request.RequestOrigin,
                        null,
                        null,
                        ct
                    );
                    if (originErr is not null)
                    {
                        ConstantTimePasswordVerificationHelper.VerifyDummy(
                            _passwordHasher,
                            request.Password
                        );
                        return originErr;
                    }
                }

                return await FailWithDummyPasswordVerifyAsync(
                    request.Identifier,
                    request.Password,
                    "Platform admin not found when explicitly selected",
                    ct
                );
            }

            return await AuthenticateSingleAdminAsync(
                platformAdmin,
                request,
                sw.ElapsedMilliseconds,
                totalSw,
                ct
            );
        }

        // ─── CASE A: Tenant-scoped login (/login?_tenant=X or tenant subdomain) ───
        // Strict domain isolation: only match admin in that exact tenant.
        if (requestedTenantId.HasValue)
        {
            sw.Start();
            var admin = await _adminRepository.GetByIdentifierForLoginAsync(
                request.Identifier,
                requestedTenantId,
                ct
            );
            sw.Stop();

            if (admin == null)
            {
                return await FailWithDummyPasswordVerifyAsync(
                    request.Identifier,
                    request.Password,
                    "User not found or does not belong to this domain",
                    ct
                );
            }

            return await AuthenticateSingleAdminAsync(
                admin,
                request,
                sw.ElapsedMilliseconds,
                totalSw,
                ct
            );
        }

        // ─── CASE B: Platform login (no tenantId) ─────────────────────────────────
        //
        // Industry-standard credentials-first discovery:
        //   • Email   → cross-tenant discovery (may match platform + multiple tenants)
        //   • Username → platform admin lookup ONLY (usernames are tenant-unique by design)
        //
        // Password is validated against ALL matches. Only workspaces where the
        // password is correct are presented in the picker. This handles the real-world
        // case where a user changes their password in one tenant but not another.

        var isEmail = request.Identifier.Contains('@', StringComparison.Ordinal);

        if (!isEmail)
        {
            // ── CASE B-USERNAME: Platform-domain username lookup ──────────────────
            // Usernames cannot be discovered cross-tenant, so we only look up
            // the platform admin (TenantId = null). Tenant admins must use their
            // tenant domain (?_tenant=CODE) to log in with a username, or they
            // must use their email on the platform login page.
            sw.Start();
            var platformAdmin = await _adminRepository.GetByIdentifierForLoginAsync(
                request.Identifier,
                null,
                ct
            );
            sw.Stop();

            if (platformAdmin == null)
            {
                if (_authOriginPolicyEvaluator is not null)
                {
                    var originErr = await _authOriginPolicyEvaluator.ValidateAdminLoginOriginAsync(
                        request.RequestOrigin,
                        null,
                        null,
                        ct
                    );
                    if (originErr is not null)
                    {
                        ConstantTimePasswordVerificationHelper.VerifyDummy(
                            _passwordHasher,
                            request.Password
                        );
                        return originErr;
                    }
                }

                return await FailWithDummyPasswordVerifyAsync(
                    request.Identifier,
                    request.Password,
                    "Platform admin not found by username — use email or log in via tenant domain",
                    ct
                );
            }

            return await AuthenticateSingleAdminAsync(
                platformAdmin,
                request,
                sw.ElapsedMilliseconds,
                totalSw,
                ct
            );
        }

        return await DiscoverEmailWorkspacesAsync(request, sw, totalSw, ct);
    }
}
