using System.Security.Cryptography;
using System.Text;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Settings;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.Common;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using AdminEntity = Identity.Domain.Entities.Admin;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Handler for RegisterTenantSelfServiceCommand.
///
/// Orchestrates self-service signup registration (Identity-only transaction):
///   1. Validate email verification token (HMAC-signed, 15-min TTL)
///   2. Validate subdomain (format + reserved + uniqueness)
///   3. Hash password (Argon2id)
///   4. Create Tenant + TenantSettings (eager — GAP-C3)
///   5. Create Super Admin role (0 permissions — populated by edition bridge)
///   6. Create Default role (0 permissions)
///   7. Create Admin (owner) with activated account
///   8a. FREE edition  → issue JWT immediately; Mode = "active"
///   8b. TRIAL/PAID    → create SignupSession (AwaitingPayment); Mode = "checkout"
///       Host controller dispatches AssignEditionSelfServiceCommand (Entitlements)
///       which creates the Stripe Checkout session and updates SignupSession.
///
/// Clean Architecture note: this handler lives in Identity.Application and CANNOT
/// reference Entitlements types. The "checkout" path returns TenantId and EditionId
/// so the Host controller can dispatch AssignEditionSelfServiceCommand cross-module.
///
/// GAP-M1 FIX: Removed GetAllAsync permission grant — permissions come from edition features.
/// </summary>
public sealed partial class RegisterTenantSelfServiceCommandHandler
    : IRequestHandler<RegisterTenantSelfServiceCommand, Result<SelfServiceSignupResult>>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly ISignupSessionRepository _signupSessionRepository;
    private readonly IJwtService _jwtService;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITenantPasswordValidator _passwordValidator;
    private readonly IPasswordMutationService _passwordMutationService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAdminSecurityService _adminSecurityService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEmailSender _emailSender;
    private readonly IAuditService _auditService;
    private readonly IConfiguration _configuration;
    private readonly ILocalizer _l;
    private readonly IMapper _mapper;
    private readonly ILogger<RegisterTenantSelfServiceCommandHandler> _logger;
    private readonly TenancySettings _tenancySettings;
    private readonly ICacheService? _cache;
    private readonly ITenantDomainRepository? _tenantDomainRepository;

    /// <summary>
    /// Initializes a new instance of the <see cref="RegisterTenantSelfServiceCommandHandler"/> class.
    /// </summary>
    public RegisterTenantSelfServiceCommandHandler(
        ITenantRepository tenantRepository,
        IRoleRepository roleRepository,
        IAdminRepository adminRepository,
        IRefreshTokenRepository refreshTokenRepository,
        ISignupSessionRepository signupSessionRepository,
        IJwtService jwtService,
        IPasswordHasher passwordHasher,
        ITenantPasswordValidator passwordValidator,
        IPasswordMutationService passwordMutationService,
        IIdentityUnitOfWork unitOfWork,
        IAdminSecurityService adminSecurityService,
        IAdminPermissionCache permissionCache,
        IIdEncryptionService idEncryption,
        IEmailSender emailSender,
        IAuditService auditService,
        IConfiguration configuration,
        ILocalizer localizer,
        IMapper mapper,
        ILogger<RegisterTenantSelfServiceCommandHandler> logger,
        IOptions<TenancySettings> tenancySettings,
        ICacheService? cache = null,
        ITenantDomainRepository? tenantDomainRepository = null
    )
    {
        _tenantRepository = tenantRepository;
        _roleRepository = roleRepository;
        _adminRepository = adminRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _signupSessionRepository = signupSessionRepository;
        _jwtService = jwtService;
        _passwordHasher = passwordHasher;
        _passwordValidator = passwordValidator;
        _passwordMutationService = passwordMutationService;
        _unitOfWork = unitOfWork;
        _adminSecurityService = adminSecurityService;
        _permissionCache = permissionCache;
        _idEncryption = idEncryption;
        _emailSender = emailSender;
        _auditService = auditService;
        _configuration = configuration;
        _l = localizer;
        _mapper = mapper;
        _logger = logger;
        _tenancySettings = tenancySettings.Value;
        _cache = cache;
        _tenantDomainRepository = tenantDomainRepository;
    }

    /// <summary>
    /// Processes self-service tenant registration across email validation, workspace provisioning, and onboarding mode.
    /// </summary>
    public async Task<Result<SelfServiceSignupResult>> Handle(
        RegisterTenantSelfServiceCommand request,
        CancellationToken ct
    )
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var subdomain = ReservedSubdomainPolicy.Normalize(request.Subdomain);

        // ═══════════════════════════════════════════════════════════════════
        // Step 1: Validate email verification token
        // ═══════════════════════════════════════════════════════════════════
        var hmacSecret =
            _configuration["SignupSecurity:HmacKey"] ?? _configuration["Jwt:Secret"];
        if (string.IsNullOrEmpty(hmacSecret))
        {
            return Error.Problem(
                "signup_hmac_not_configured",
                "SignupSecurity:HmacKey or Jwt:Secret not configured"
            );
        }

        if (
            !VerifySignupOtpCommandHandler.TryValidateAndExtractNonce(
                request.EmailVerificationToken,
                email,
                hmacSecret,
                out var verificationNonce
            )
        )
        {
            _logger.LogWarning(
                "Self-service signup: invalid/expired verification token for email hash {EmailHash}",
                email.GetHashCode()
            );
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Email verification token is invalid or expired. Please verify your email again."
            );
        }

        var passwordValidation = await _passwordValidator.ValidateAsync(
            request.Password,
            tenantId: null,
            new PasswordValidationContext(
                Email: email,
                Username: request.Username,
                TenantName: request.WorkspaceName,
                TenantCode: subdomain
            ),
            ct
        );
        if (passwordValidation.IsFailure)
        {
            return passwordValidation.Error;
        }

        var jwtSecret = _configuration["Jwt:Secret"] ?? hmacSecret;

        if (_cache is not null)
        {
            var claimed = await _cache.TryAddAsync(
                $"signup:email-token:{verificationNonce}",
                "1",
                TimeSpan.FromMinutes(15),
                ct
            );
            if (!claimed)
            {
                _logger.LogWarning(
                    "Self-service signup: replayed email verification token for email hash {EmailHash}",
                    email.GetHashCode()
                );
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Email verification token has already been used. Please verify your email again."
                );
            }
        }

        // ═══════════════════════════════════════════════════════════════════
        // Step 2: Validate subdomain (format + reserved + uniqueness)
        // ═══════════════════════════════════════════════════════════════════
        if (!ReservedSubdomainPolicy.IsValidFormat(subdomain))
        {
            return Error.Validation(ErrorCodes.InvalidFormat, _l["signup.subdomainInvalidFormat"]);
        }

        if (ReservedSubdomainPolicy.IsReserved(subdomain, _configuration))
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["signup.subdomainReserved", new { subdomain }]
            );
        }

        if (await _tenantRepository.CodeExistsAsync(subdomain.ToUpperInvariant(), null, ct))
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                "This subdomain is already taken. Please choose another."
            );
        }

        if (
            _tenantDomainRepository is not null
            && await _tenantDomainRepository.DomainExistsAsync(
                $"{subdomain}.{_tenancySettings.PlatformDomain}",
                ct: ct
            )
        )
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                "This subdomain is already taken. Please choose another."
            );
        }

        // ═══════════════════════════════════════════════════════════════════
        // Step 3: Hash password (Argon2id)
        // ═══════════════════════════════════════════════════════════════════
        var passwordHash = _passwordHasher.Hash(request.Password);

        // ═══════════════════════════════════════════════════════════════════
        // Step 4: Parse full name
        // ═══════════════════════════════════════════════════════════════════
        var nameParts = request
            .FullName.Trim()
            .Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        var firstName = nameParts.Length > 0 ? nameParts[0] : "Admin";
        var lastName = nameParts.Length > 1 ? nameParts[1] : string.Empty;

        // ═══════════════════════════════════════════════════════════════════
        var provisionResult = await ProvisionTenantWorkspaceAsync(
            request,
            email,
            subdomain,
            passwordHash,
            firstName,
            lastName,
            ct
        );
        if (provisionResult.IsFailure)
            return provisionResult.Error;

        var provisioned = provisionResult.Value;
        var checkoutMode = (request.CheckoutMode ?? "free").ToLowerInvariant();

        if (checkoutMode is "trial" or "checkout")
        {
            return await CreateCheckoutSessionResultAsync(
                request,
                email,
                subdomain,
                checkoutMode,
                jwtSecret,
                provisioned.TenantId,
                provisioned.TenantCode,
                provisioned.AdminId,
                ct
            );
        }

        return await IssueFreeSignupTokensAsync(
            request,
            email,
            subdomain,
            firstName,
            provisioned.TenantId,
            provisioned.TenantCode,
            provisioned.AdminId,
            provisioned.SuperAdminUser,
            ct
        );
    }
}
