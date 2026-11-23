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
/// Partial implementation of <see cref="RegisterTenantSelfServiceCommandHandler"/>.
/// </summary>
public sealed partial class RegisterTenantSelfServiceCommandHandler
{
    /// <summary>
    /// Creates a pending <see cref="SignupSession"/> and returns the Phase 1 checkout handoff result.
    /// </summary>
    private async Task<Result<SelfServiceSignupResult>> CreateCheckoutSessionResultAsync(
        RegisterTenantSelfServiceCommand request,
        string email,
        string subdomain,
        string checkoutMode,
        string jwtSecret,
        Guid tenantId,
        string tenantCode,
        Guid adminId,
        CancellationToken ct
    )
    {
        var hmacKey = _configuration["SignupSecurity:HmacKey"] ?? jwtSecret;
        if (string.IsNullOrEmpty(hmacKey))
        {
            return Error.Problem(
                "hmac_not_configured",
                "Neither SignupSecurity:HmacKey nor Jwt:Secret is configured"
            );
        }

        // Create a signed ref for the frontend to poll
        var sessionRef = GenerateSignupRef(email, hmacKey);

        var pendingTtlHours = _configuration.GetValue<int>("Signup:PendingTtlHours", 24);

        // EditionId arrives encrypted from the public API — decrypt for the opaque snapshot
        var editionGuid = _idEncryption.TryDecrypt(request.EditionId ?? string.Empty) ?? Guid.Empty;

        // Opaque snapshot of Entitlements' BillingCycle enum (Monthly=1, Yearly=2) — no cross-module reference
        var billingCycle = string.Equals(
            request.BillingCycle,
            "yearly",
            StringComparison.OrdinalIgnoreCase
        )
            ? 2
            : 1;
        var currency = Enum.TryParse<Core.Domain.Enums.Currency>(
            request.Currency,
            true,
            out var cur
        )
            ? (int)cur
            : (int)Core.Domain.Enums.Currency.USD;

        var session = SignupSession.Create(
            sessionRef: sessionRef,
            tenantId: tenantId,
            email: email,
            editionId: editionGuid,
            billingCycle: billingCycle,
            currency: currency,
            defaultLocale: request.DefaultLocale ?? "en",
            status: SignupSessionStatus.Pending,
            expiresAt: DateTime.UtcNow.AddHours(pendingTtlHours),
            createdAt: DateTime.UtcNow
        );

        await _signupSessionRepository.AddAsync(session, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Self-service signup Phase 1 complete (checkout mode). TenantId: {TenantId}, "
                + "AdminId: {AdminId}, Subdomain: {Subdomain}, Mode: {Mode}",
            tenantId,
            adminId,
            subdomain,
            checkoutMode
        );

        _ = _auditService.LogSecurityEventAsync(
            "tenant.self_service_phase1_complete",
            $"Tenant '{request.WorkspaceName}' ({subdomain}) Phase 1 complete — awaiting Stripe checkout",
            CancellationToken.None
        );

        return new SelfServiceSignupResult(
            Mode: "checkout",
            AccessToken: null,
            RefreshToken: null,
            ExpiresAt: null,
            TenantId: _idEncryption.Encrypt(tenantId),
            TenantCode: tenantCode,
            TenantName: request.WorkspaceName.Trim(),
            RedirectUrl: null,
            UserProfile: null,
            CheckoutUrl: null, // Populated by Host after AssignEditionSelfServiceCommand
            SignupRef: sessionRef
        );
    }

    /// <summary>
    /// Issues an immediate JWT and refresh token pair for free-edition self-service signups.
    /// </summary>
    private async Task<Result<SelfServiceSignupResult>> IssueFreeSignupTokensAsync(
        RegisterTenantSelfServiceCommand request,
        string email,
        string subdomain,
        string firstName,
        Guid tenantId,
        string tenantCode,
        Guid adminId,
        AdminEntity superAdminUser,
        CancellationToken ct
    )
    {
        // ── FREE path: Issue JWT immediately ──
        var adminWithRoles = await _adminRepository.GetWithRolesAsync(adminId, ct);
        if (adminWithRoles == null)
        {
            _logger.LogError(
                "Self-service signup: failed to load admin with roles after creation. AdminId: {AdminId}",
                adminId
            );
            return Error.Problem(
                "signup_failed",
                "An error occurred during signup. Please try again."
            );
        }

        string accessToken;
        string refreshTokenValue;
        DateTime accessExpiresAt;
        bool requireMfaEnrollment = false;
        Identity.Application.DTOs.Admin.AdminResponse? userProfile;

        if (_sessionIssuerService is not null)
        {
            var session = await _sessionIssuerService.IssueAdminSessionAsync(
                new AdminSessionIssueRequest(
                    Admin: superAdminUser,
                    PreloadedAdminWithRoles: adminWithRoles,
                    StaySignedIn: false,
                    DeviceInfo: request.DeviceInfo,
                    IpAddress: request.IpAddress,
                    EnforceMfaChallenge: false,
                    CheckPasswordExpiry: false,
                    EnforceConcurrentSessionLimit: false,
                    CommitUnitOfWork: true,
                    RecordLoginActivity: true,
                    PolicyTenantIdOverride: tenantId
                ),
                ct
            );
            if (session.IsFailure)
                return session.Error;

            accessToken = session.Value.Tokens.AccessToken;
            refreshTokenValue = session.Value.Tokens.RefreshToken;
            accessExpiresAt = session.Value.Tokens.ExpiresAt;
            requireMfaEnrollment = session.Value.Tokens.RequireMfaEnrollment;
            userProfile = session.Value.Tokens.UserProfile;
        }
        else
        {
            var tokenData = _adminSecurityService.ExtractTokenData(adminWithRoles);
            _permissionCache.PrimeCache(
                adminId,
                tokenData.Roles,
                tokenData.Permissions,
                tokenData.RestrictedFields,
                tokenData.PermissionScopes,
                tokenData.IsSystemProtectedAdmin
            );

            accessToken = _jwtService.GenerateAdminToken(
                adminId,
                email,
                tokenData.TenantId,
                tokenData.HierarchyPath,
                false
            );
            refreshTokenValue = _jwtService.GenerateRefreshToken();
            var now = DateTime.UtcNow;

            var refreshToken = new RefreshToken
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                Token = refreshTokenValue,
                CreatedAt = now,
                ExpiresAt = now.AddHours(24),
                AbsoluteExpiresAt = now.AddHours(24),
                DeviceInfo = request.DeviceInfo,
                IpAddress = request.IpAddress,
            };

            await _refreshTokenRepository.AddAsync(refreshToken, ct);
            superAdminUser.LastLoginAt = now;
            await _unitOfWork.SaveChangesAsync(ct);

            accessExpiresAt = _jwtService.GetAccessTokenExpiresAtUtc(new DateTimeOffset(now, TimeSpan.Zero));
            if (accessExpiresAt == default)
            {
                var minutes = _jwtService.ExpiryMinutes > 0 ? _jwtService.ExpiryMinutes : 30;
                accessExpiresAt = now.AddMinutes(minutes);
            }

            userProfile = _mapper.Map<Identity.Application.DTOs.Admin.AdminResponse>(adminWithRoles);
        }

        // ── Audit + Welcome Email (fire-and-forget) ──
        _ = _auditService.LogSecurityEventAsync(
            "tenant.self_service_created",
            $"Tenant '{request.WorkspaceName}' ({subdomain}) created via self-service signup (free edition)",
            CancellationToken.None
        );

        _ = Task.Run(
            async () =>
            {
                try
                {
                    await _emailSender
                        .ForRole(EmailSenderRole.Support)
                        .SendTemplatedEmailAsync(
                            email,
                            "WelcomeSelfService",
                            new Dictionary<string, string>
                            {
                                { "TenantName", request.WorkspaceName.Trim() },
                                { "AdminName", firstName },
                                { "Subdomain", subdomain },
                                {
                                    "LoginUrl",
                                    $"https://{subdomain}.{_tenancySettings.PlatformDomain}"
                                },
                            },
                            CancellationToken.None
                        );
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(
                        ex,
                        "Failed to send welcome email for self-service signup: {EmailHash}",
                        email.GetHashCode()
                    );
                }
            },
            CancellationToken.None
        );

        _logger.LogInformation(
            "Self-service signup completed (free). TenantId: {TenantId}, AdminId: {AdminId}, Subdomain: {Subdomain}",
            tenantId,
            adminId,
            subdomain
        );

        return new SelfServiceSignupResult(
            Mode: "active",
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: accessExpiresAt,
            TenantId: _idEncryption.Encrypt(tenantId),
            TenantCode: tenantCode,
            TenantName: request.WorkspaceName.Trim(),
            RedirectUrl: "/",
            UserProfile: userProfile,
            CheckoutUrl: null,
            SignupRef: null,
            RequireMfaEnrollment: requireMfaEnrollment
        );
    }
}
