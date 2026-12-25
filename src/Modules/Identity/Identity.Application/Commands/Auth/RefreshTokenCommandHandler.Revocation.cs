using System.Text.Json;
using Core.Domain.Entities;
using Core.Domain.RowLevelSecurity;
using Identity.Domain.Entities;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Provides refresh token revocation and reuse-detection helpers for <see cref="RefreshTokenCommandHandler"/>.
/// </summary>
public sealed partial class RefreshTokenCommandHandler
{
    private async Task RevokeAccountSessionsAsync(RefreshToken token, CancellationToken ct)
    {
        var accountId = token.UserId ?? token.CustomerAccountId;
        using (
            var rlsScope = _rlsElevation?.Begin(
                RlsElevationReason.PreAuthLookup,
                "RefreshTokenCommandHandler.RevokeAccountSessionsAsync"
            )
        )
        {
            await _unitOfWork.ExecuteInTransactionAsync(
                async transactionCt =>
                {
                    if (token.UserId.HasValue)
                    {
                        await _refreshTokenRepository.RevokeAllForAdminAsync(
                            token.UserId.Value,
                            "Refresh token reuse detected",
                            transactionCt
                        );
                    }
                    else if (token.CustomerAccountId.HasValue)
                    {
                        await _refreshTokenRepository.RevokeAllForCustomerAccountAsync(
                            token.CustomerAccountId.Value,
                            "Refresh token reuse detected",
                            transactionCt
                        );
                    }

                    if (accountId.HasValue)
                    {
                        // Persist the access-token cutoff before UnitOfWork saves and commits the
                        // refresh-token revocations. Cache failure therefore rolls back the transaction.
                        await _accountRevocationCache.MarkRevokedAsync(
                            accountId.Value,
                            transactionCt
                        );
                    }
                },
                ct
            );
        }

        if (token.UserId.HasValue)
        {
            _permissionCache.InvalidateAdmin(token.UserId.Value);
            _auditHubSubscriptions?.RequestAdminRevocation(token.UserId.Value);
            if (_sudoService is not null)
                await _sudoService.LockAsync(token.UserId.Value, ct);
        }

        if (_auditService is not null && accountId.HasValue)
        {
            await _auditService.LogSecurityEventAsync(
                AuditEventTypes.RefreshTokenReuseDetected,
                JsonSerializer.Serialize(
                    new
                    {
                        AccountId = accountId.Value,
                        UserId = token.UserId,
                        CustomerAccountId = token.CustomerAccountId,
                        TokenId = token.Id,
                        DeviceInfo = token.DeviceInfo,
                        IpAddress = token.IpAddress,
                    }
                ),
                ct
            );
        }
    }
}
