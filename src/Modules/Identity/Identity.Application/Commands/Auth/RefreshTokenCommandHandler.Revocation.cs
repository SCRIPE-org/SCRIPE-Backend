using Identity.Domain.Entities;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Provides refresh token revocation and reuse-detection helpers for <see cref="RefreshTokenCommandHandler"/>.
/// </summary>
public sealed partial class RefreshTokenCommandHandler
{
    private async Task RevokeAccountSessionsAsync(RefreshToken token, CancellationToken ct)
    {
        await _unitOfWork.ExecuteInTransactionAsync(
            async transactionCt =>
            {
                if (token.AdminId.HasValue)
                {
                    await _refreshTokenRepository.RevokeAllForAdminAsync(
                        token.AdminId.Value,
                        "Refresh token reuse detected",
                        transactionCt
                    );
                }
                else if (token.UserId.HasValue)
                {
                    await _refreshTokenRepository.RevokeAllForUserAsync(
                        token.UserId.Value,
                        "Refresh token reuse detected",
                        transactionCt
                    );
                }

                var accountId = token.AdminId ?? token.UserId;
                if (accountId.HasValue)
                {
                    // Persist the access-token cutoff before UnitOfWork saves and commits the
                    // refresh-token revocations. Cache failure therefore rolls back the transaction.
                    await _accountRevocationCache.MarkRevokedAsync(accountId.Value, transactionCt);
                }
            },
            ct
        );

        if (token.AdminId.HasValue)
        {
            _permissionCache.InvalidateAdmin(token.AdminId.Value);
        }
    }
}
