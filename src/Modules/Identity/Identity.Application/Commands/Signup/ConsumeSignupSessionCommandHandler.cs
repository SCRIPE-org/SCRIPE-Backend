using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Settings;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Handles ConsumeSignupSessionCommand — atomically consumes a completed SignupSession
/// and issues JWT credentials to the client.
///
/// Single-use enforcement (G16): uses AtomicConsumeAsync which executes a conditional
/// SQL UPDATE in one round-trip, preventing any concurrent duplicate-consume race.
///
/// Returns "already_consumed" error if the ref has already been used (409).
/// Returns "session_not_found" if ref is unknown, expired, or not yet Active (400).
/// </summary>
public sealed class ConsumeSignupSessionCommandHandler
    : IRequestHandler<ConsumeSignupSessionCommand, Result<SignupCompleteResult>>
{
    private readonly ISignupSessionRepository _sessions;
    private readonly IAdminRepository _adminRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IJwtService _jwtService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAdminSecurityService _adminSecurityService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;
    private readonly TenancySettings _tenancySettings;
    private readonly ILogger<ConsumeSignupSessionCommandHandler> _logger;
    private readonly ISessionIssuerService? _sessionIssuerService;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConsumeSignupSessionCommandHandler"/> class.
    /// </summary>
    public ConsumeSignupSessionCommandHandler(
        ISignupSessionRepository sessions,
        IAdminRepository adminRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IJwtService jwtService,
        IIdentityUnitOfWork unitOfWork,
        IAdminSecurityService adminSecurityService,
        IAdminPermissionCache permissionCache,
        IIdEncryptionService idEncryption,
        IMapper mapper,
        IOptions<TenancySettings> tenancySettings,
        ILogger<ConsumeSignupSessionCommandHandler> logger,
        ISessionIssuerService? sessionIssuerService = null
    )
    {
        _sessions = sessions;
        _adminRepository = adminRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _jwtService = jwtService;
        _unitOfWork = unitOfWork;
        _adminSecurityService = adminSecurityService;
        _permissionCache = permissionCache;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _tenancySettings = tenancySettings.Value;
        _logger = logger;
        _sessionIssuerService = sessionIssuerService;
    }

    /// <summary>
    /// Handles the consume signup session operation.
    /// </summary>
    public async Task<Result<SignupCompleteResult>> Handle(
        ConsumeSignupSessionCommand request,
        CancellationToken ct
    )
    {
        // ── Peek at the session BEFORE atomic consume to give descriptive errors ──
        var existing = await _sessions.GetByRefAsync(request.SignupRef, ct);
        if (existing == null)
        {
            return Error.NotFound(
                "session_not_found",
                "This signup link is invalid or has expired. Please start a new signup."
            );
        }

        if (existing.Status == SignupSessionStatus.Consumed)
        {
            _logger.LogWarning(
                "ConsumeSignupSession: ref already consumed at {UsedAt}",
                existing.UsedAt
            );
            return Error.Conflict(
                "already_consumed",
                "This signup session has already been used. Please log in with your credentials."
            );
        }

        if (existing.Status != SignupSessionStatus.Active)
        {
            _logger.LogWarning(
                "ConsumeSignupSession: ref status is {Status} — not consumable",
                existing.Status
            );
            return Error.Validation(
                "session_not_ready",
                $"Signup session is in status '{existing.Status}' — cannot complete yet. Please wait a moment and try again."
            );
        }

        // ── Atomic consume (single-use enforcement) ──
        var consumed = await _sessions.AtomicConsumeAsync(request.SignupRef, ct);
        if (consumed == null)
        {
            // Race condition — another request consumed it in the tiny window between peek and atomic UPDATE
            _logger.LogWarning(
                "ConsumeSignupSession: atomic consume returned null (race condition) for ref hash {RefHash}",
                request.SignupRef.GetHashCode()
            );
            return Error.Conflict(
                "already_consumed",
                "This signup session has already been used. Please log in with your credentials."
            );
        }

        // ── Load the tenant admin to issue JWT ──
        if (!consumed.TenantId.HasValue)
        {
            _logger.LogError(
                "ConsumeSignupSession: consumed session has no TenantId. SessionId: {Id}",
                consumed.Id
            );
            return Error.Problem(
                "incomplete_session",
                "An error occurred completing your signup. Please contact support."
            );
        }

        // Find the owner admin for this tenant (protected admin = the one created at signup)
        var ownerAdmin = await _adminRepository.GetProtectedAdminAsync(consumed.TenantId.Value, ct);
        if (ownerAdmin == null)
        {
            _logger.LogError(
                "ConsumeSignupSession: no protected admin found for TenantId {TenantId}",
                consumed.TenantId.Value
            );
            return Error.Problem(
                "admin_not_found",
                "An error occurred completing your signup. Please contact support."
            );
        }

        // Load with roles for JWT generation
        var admin = await _adminRepository.GetWithRolesAsync(ownerAdmin.Id, ct);
        if (admin == null)
        {
            _logger.LogError(
                "ConsumeSignupSession: no owner admin found for TenantId {TenantId}",
                consumed.TenantId.Value
            );
            return Error.Problem(
                "admin_not_found",
                "An error occurred completing your signup. Please contact support."
            );
        }

        if (_sessionIssuerService is not null)
        {
            var issued = await _sessionIssuerService.IssueAdminSessionAsync(
                new AdminSessionIssueRequest(
                    Admin: admin,
                    PreloadedAdminWithRoles: admin,
                    StaySignedIn: false,
                    DeviceInfo: request.DeviceInfo,
                    IpAddress: request.IpAddress,
                    CheckPasswordExpiry: false,
                    RecordLoginActivity: true,
                    CommitUnitOfWork: true
                ),
                ct
            );
            if (issued.IsFailure)
            {
                return Result.Failure<SignupCompleteResult>(issued.Error);
            }

            var tokens = issued.Value.Tokens;
            _logger.LogInformation(
                "ConsumeSignupSession: JWT issued for TenantId {TenantId}, AdminId {AdminId}",
                consumed.TenantId,
                admin.Id
            );

            return new SignupCompleteResult(
                AccessToken: tokens.AccessToken ?? string.Empty,
                RefreshToken: tokens.RefreshToken ?? string.Empty,
                ExpiresAt: tokens.ExpiresAt,
                TenantId: _idEncryption.Encrypt(consumed.TenantId.Value),
                TenantCode: admin.Tenant?.Code ?? admin.TenantId?.ToString() ?? string.Empty,
                TenantName: string.Empty,
                RedirectUrl: "/",
                UserProfile: tokens.UserProfile,
                RequireMfaEnrollment: tokens.RequireMfaEnrollment
            );
        }

        var tokenData = _adminSecurityService.ExtractTokenData(admin);

        _permissionCache.PrimeCache(
            admin.Id,
            tokenData.Roles,
            tokenData.Permissions,
            tokenData.RestrictedFields,
            tokenData.PermissionScopes,
            tokenData.IsSystemProtectedAdmin
        );

        var now = DateTime.UtcNow;
        var accessToken = _jwtService.GenerateAdminToken(
            admin.Id,
            admin.Email,
            tokenData.TenantId,
            tokenData.HierarchyPath,
            false
        );

        var refreshTokenValue = _jwtService.GenerateRefreshToken();
        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            AdminId = admin.Id,
            TenantId = admin.TenantId,
            Token = refreshTokenValue,
            CreatedAt = now,
            ExpiresAt = now.AddDays(7),
            AbsoluteExpiresAt = now.AddDays(7),
            DeviceInfo = request.DeviceInfo,
            IpAddress = request.IpAddress,
        };

        await _refreshTokenRepository.AddAsync(refreshToken, ct);
        admin.LastLoginAt = now;
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "ConsumeSignupSession: JWT issued for TenantId {TenantId}, AdminId {AdminId}",
            consumed.TenantId,
            admin.Id
        );

        var userProfile = _mapper.Map<Identity.Application.DTOs.Admin.AdminResponse>(admin);

        return new SignupCompleteResult(
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: JwtExpiryHelper.ComputeAccessExpiresAtUtc(_jwtService, now),
            TenantId: _idEncryption.Encrypt(consumed.TenantId.Value),
            TenantCode: admin.Tenant?.Code ?? admin.TenantId?.ToString() ?? string.Empty,
            TenantName: string.Empty, // Frontend can call /profile for display name
            RedirectUrl: "/",
            UserProfile: userProfile
        );
    }
}
