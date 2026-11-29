using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Initiates an administrator password reset via 6-digit OTP or single-use magic-link reset token.
/// Persists multi-workspace / tenant-scoped recovery grants in <see cref="PasswordResetToken"/> without
/// creating phantom OTP rows or revealing account existence / rate-limit state in HTTP status codes.
/// </summary>
public sealed partial class AdminRequestPasswordResetCommandHandler
    : IRequestHandler<AdminRequestPasswordResetCommand, Result<OtpSendResponse>>
{
    private static readonly OtpSendResponse UniformAcceptedResponse = new(true, null, null);

    private readonly IOtpService _otpService;
    private readonly IEmailSender _emailSender;
    private readonly IAdminRepository _adminRepository;
    private readonly IPasswordResetTokenRepository _passwordResetTokenRepository;
    private readonly ITenantUrlResolver _tenantUrlResolver;
    private readonly ISecurityPolicyService _securityPolicyService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILogger<AdminRequestPasswordResetCommandHandler> _logger;
    private readonly ITenantRepository? _tenantRepository;

    /// <summary>
    /// Initializes a new instance of the <see cref="AdminRequestPasswordResetCommandHandler"/> class.
    /// </summary>
    public AdminRequestPasswordResetCommandHandler(
        IOtpService otpService,
        IEmailSender emailSender,
        IAdminRepository adminRepository,
        IPasswordResetTokenRepository passwordResetTokenRepository,
        ITenantUrlResolver tenantUrlResolver,
        ISecurityPolicyService securityPolicyService,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        ILogger<AdminRequestPasswordResetCommandHandler> logger,
        ITenantRepository? tenantRepository = null
    )
    {
        _otpService = otpService;
        _emailSender = emailSender;
        _adminRepository = adminRepository;
        _passwordResetTokenRepository = passwordResetTokenRepository;
        _tenantUrlResolver = tenantUrlResolver;
        _securityPolicyService = securityPolicyService;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _logger = logger;
        _tenantRepository = tenantRepository;
    }

    /// <summary>
    /// Handles <see cref="AdminRequestPasswordResetCommand"/> with uniform anti-enumeration semantics.
    /// </summary>
    public async Task<Result<OtpSendResponse>> Handle(
        AdminRequestPasswordResetCommand request,
        CancellationToken ct
    )
    {
        var normalizedEmail = PasswordRecoveryHelpers.NormalizeEmail(request.Email);

        Guid? scopedTenantId = null;
        if (!string.IsNullOrWhiteSpace(request.TenantId))
        {
            scopedTenantId = _idEncryption.TryDecrypt(request.TenantId);
            if (!scopedTenantId.HasValue)
            {
                return UniformAcceptedResponse;
            }
        }

        var candidates = await _adminRepository.FindByEmailAcrossTenantsAsync(normalizedEmail, ct);
        var eligibleAdmins = candidates
            .Where(PasswordRecoveryHelpers.IsEligibleAdmin)
            .Where(a =>
                !scopedTenantId.HasValue
                || (
                    scopedTenantId.Value == Guid.Empty
                        ? !a.TenantId.HasValue
                        : a.TenantId == scopedTenantId.Value
                )
            )
            .ToList();

        if (eligibleAdmins.Count == 0)
        {
            return UniformAcceptedResponse;
        }

        // PWD-03: Exclude workspaces that enforce SsoOnly so local password recovery cannot bypass SSO.
        var hybridEligibleAdmins = new List<Domain.Entities.Admin>(eligibleAdmins.Count);
        foreach (var candidate in eligibleAdmins)
        {
            if (
                !await TenantSsoPolicyHelper.IsSsoOnlyTenantAsync(
                    candidate.Tenant,
                    candidate.TenantId,
                    _securityPolicyService,
                    _tenantRepository,
                    ct
                )
            )
            {
                hybridEligibleAdmins.Add(candidate);
            }
        }
        eligibleAdmins = hybridEligibleAdmins;
        if (eligibleAdmins.Count == 0)
        {
            return UniformAcceptedResponse;
        }

        var primaryAdmin = eligibleAdmins[0];
        var tokenScopeTenantId =
            scopedTenantId.HasValue && scopedTenantId.Value != Guid.Empty
                ? scopedTenantId
                : (eligibleAdmins.Count == 1 ? primaryAdmin.TenantId : null);

        var policy = await _securityPolicyService.GetEffectivePolicyAsync(tokenScopeTenantId, ct);
        var verification = policy.Verification;
        var ttlMinutes = Math.Max(1, verification.PasswordResetExpirationMinutes);
        var now = DateTime.UtcNow;
        var cooldownWindowStart = now.AddMinutes(-Math.Max(1, verification.ResendWindowMinutes));

        var otpCheck = await _otpService.CanSendOtpAsync(
            normalizedEmail,
            OtpPurpose.PasswordReset,
            ct
        );
        var recentMagicLinks = await _passwordResetTokenRepository.CountRecentByEmailAsync(
            normalizedEmail,
            PasswordResetToken.PurposeMagicLink,
            cooldownWindowStart,
            scopedTenantId: null,
            ct
        );

        // Enforce unified cooldown across OTP + magic-link without killing active OTP rows.
        if (
            otpCheck is not null
            && (!otpCheck.CanSend || recentMagicLinks >= otpCheck.AttemptsRemaining)
        )
        {
            return UniformAcceptedResponse;
        }

        // Revoke stale prior reset links/grants/scopes without resetting CreatedAt cooldown counts.
        await _passwordResetTokenRepository.InvalidateActiveByEmailAsync(
            normalizedEmail,
            PasswordResetToken.PurposeMagicLink,
            now,
            tokenScopeTenantId,
            ct
        );
        await _passwordResetTokenRepository.InvalidateActiveByEmailAsync(
            normalizedEmail,
            PasswordResetToken.PurposeResetGrant,
            now,
            tokenScopeTenantId,
            ct
        );
        await _passwordResetTokenRepository.InvalidateActiveByEmailAsync(
            normalizedEmail,
            PasswordRecoveryHelpers.PurposeOtpScope,
            now,
            tokenScopeTenantId,
            ct
        );

        var allowedTenantIdsJson = PasswordRecoveryHelpers.SerializeAllowedTenantIds(
            eligibleAdmins.Select(a => a.TenantId)
        );
        var method = request.Method?.Trim().ToLowerInvariant() ?? "otp";

        if (method == PasswordResetToken.PurposeMagicLink)
        {
            var rawToken = PasswordRecoveryHelpers.GenerateUrlSafeToken();
            var resetToken = new PasswordResetToken
            {
                Id = Guid.NewGuid(),
                NormalizedEmail = normalizedEmail,
                TokenHash = PasswordRecoveryHelpers.ComputeLowerSha256Hex(rawToken),
                Purpose = PasswordResetToken.PurposeMagicLink,
                ScopedTenantId = tokenScopeTenantId,
                AllowedTenantIdsJson = allowedTenantIdsJson,
                ExpiresAt = now.AddMinutes(ttlMinutes),
            };

            await _passwordResetTokenRepository.AddAsync(resetToken, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            var baseResetUrl = await ResolveResetBaseUrlAsync(
                eligibleAdmins,
                scopedTenantId,
                ct
            );
            var resetLink =
                $"{baseResetUrl}#token={rawToken}&email={Uri.EscapeDataString(normalizedEmail)}";

            await SendTemplateSafelyAsync(
                normalizedEmail,
                "PasswordResetMagicLink",
                new Dictionary<string, string>
                {
                    { "ResetLink", resetLink },
                    { "ResetUrl", resetLink },
                    { "UserName", primaryAdmin.FirstName ?? primaryAdmin.Username },
                    { "ExpiresInMinutes", ttlMinutes.ToString() },
                },
                "magic-link",
                ct
            );
        }
        else
        {
            var issued = await _otpService.GenerateOtpWithMetadataAsync(
                null,
                primaryAdmin.Id,
                normalizedEmail,
                null,
                OtpPurpose.PasswordReset,
                ct
            );

            var otpScope = new PasswordResetToken
            {
                Id = Guid.NewGuid(),
                NormalizedEmail = normalizedEmail,
                TokenHash = PasswordRecoveryHelpers.ComputeLowerSha256Hex(
                    issued.OtpId.ToString("N")
                ),
                Purpose = PasswordRecoveryHelpers.PurposeOtpScope,
                ScopedTenantId = tokenScopeTenantId,
                AllowedTenantIdsJson = allowedTenantIdsJson,
                SourceCredentialId = issued.OtpId,
                ExpiresAt = now.AddMinutes(ttlMinutes),
            };
            await _passwordResetTokenRepository.AddAsync(otpScope, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            await SendTemplateSafelyAsync(
                normalizedEmail,
                "PasswordReset",
                new Dictionary<string, string>
                {
                    { "Code", issued.Code },
                    { "UserName", primaryAdmin.FirstName ?? primaryAdmin.Username },
                    { "ExpiresInMinutes", ttlMinutes.ToString() },
                },
                "OTP",
                ct
            );
        }

        return UniformAcceptedResponse;
    }
}
