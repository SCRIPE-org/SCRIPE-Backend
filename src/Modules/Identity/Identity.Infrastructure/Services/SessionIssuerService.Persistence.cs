using Core.Application.Common;
using Core.Application.Localization;
using Identity.Domain.Entities;

namespace Identity.Infrastructure.Services;

public sealed partial class SessionIssuerService
{
    private async Task<Result> PersistSessionMutationsAsync(
        RefreshToken? replaceToken,
        string replaceReason,
        RefreshToken newRefreshToken,
        Func<CancellationToken, Task>? syncTrackedPrincipalState,
        Func<CancellationToken, Task> pruneConcurrentAsync,
        bool commitUnitOfWork,
        CancellationToken ct
    )
    {
        if (replaceToken is not null && commitUnitOfWork)
        {
            var rotated = await _unitOfWork.ExecuteInTransactionAsync(
                async txCt =>
                {
                    if (
                        !await _refreshTokenRepository.TryRevokeAsync(
                            replaceToken.Id,
                            replaceReason,
                            newRefreshToken.Token,
                            txCt
                        )
                    )
                    {
                        return false;
                    }

                    await pruneConcurrentAsync(txCt);
                    await _refreshTokenRepository.AddAsync(newRefreshToken, txCt);
                    if (syncTrackedPrincipalState is not null)
                    {
                        await syncTrackedPrincipalState(txCt);
                    }

                    await _unitOfWork.SaveChangesAsync(txCt);
                    return true;
                },
                ct
            );

            return rotated
                ? Result.Success()
                : Error.Unauthorized(ErrorCodes.SessionRevoked, _l["session.revoked"]);
        }

        if (replaceToken is not null)
        {
            if (
                !await _refreshTokenRepository.TryRevokeAsync(
                    replaceToken.Id,
                    replaceReason,
                    newRefreshToken.Token,
                    ct
                )
            )
            {
                return Error.Unauthorized(ErrorCodes.SessionRevoked, _l["session.revoked"]);
            }
        }

        if (commitUnitOfWork && syncTrackedPrincipalState is not null)
        {
            // Wrap ExecuteUpdateAsync principal stamping and SaveChangesAsync in one transaction
            // so initial/OAuth/passkey logins never commit a session stamp if token persistence fails.
            await _unitOfWork.ExecuteInTransactionAsync(
                async txCt =>
                {
                    await pruneConcurrentAsync(txCt);
                    await _refreshTokenRepository.AddAsync(newRefreshToken, txCt);
                    await syncTrackedPrincipalState(txCt);
                    await _unitOfWork.SaveChangesAsync(txCt);
                },
                ct
            );

            return Result.Success();
        }

        await pruneConcurrentAsync(ct);
        await _refreshTokenRepository.AddAsync(newRefreshToken, ct);
        if (syncTrackedPrincipalState is not null)
        {
            await syncTrackedPrincipalState(ct);
        }

        if (commitUnitOfWork)
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }

        return Result.Success();
    }
}
