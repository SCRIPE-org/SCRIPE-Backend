using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;
using Identity.Domain.Entities;

namespace Identity.Application.Commands.User;

public sealed partial class ImpersonateUserCommandHandler
{
    private async Task<TokenResponse> IssueLegacyImpersonationTokensAsync(
        Identity.Domain.Entities.User admin,
        TokenGenerationModel tokenData,
        Guid? effectiveImpersonatorId,
        CancellationToken ct
    )
    {
        var now = DateTime.UtcNow;
        var accessToken = _jwtService.GenerateAdminToken(
            admin.Id,
            admin.Username,
            tokenData.TenantId,
            tokenData.HierarchyPath,
            impersonatorAdminId: effectiveImpersonatorId
        );
        var refreshTokenValue = _jwtService.GenerateRefreshToken();
        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = admin.Id,
            TenantId = admin.TenantId,
            ImpersonatorAdminId = effectiveImpersonatorId,
            Token = refreshTokenValue,
            CreatedAt = now,
            ExpiresAt = now.AddHours(8),
            AbsoluteExpiresAt = now.AddHours(8),
            DeviceInfo = _currentUser.UserAgent ?? "Impersonation",
            IpAddress = _currentUser.IpAddress,
        };
        await _refreshTokenRepository.AddAsync(refreshToken, ct);

        string? subscriptionStatus = null,
            gracePhase = null,
            editionName = null;
        if (admin.TenantId.HasValue)
        {
            var subInfo = await _subscriptionStatusProvider.GetTenantSubscriptionInfoAsync(
                admin.TenantId.Value,
                ct
            );
            subscriptionStatus = subInfo?.Status;
            gracePhase = subInfo?.GracePhase;
            editionName = subInfo?.EditionName;
        }

        return new TokenResponse(
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: JwtExpiryHelper.ComputeAccessExpiresAtUtc(_jwtService, now),
            SubscriptionStatus: subscriptionStatus,
            GracePhase: gracePhase,
            EditionName: editionName
        );
    }
}
