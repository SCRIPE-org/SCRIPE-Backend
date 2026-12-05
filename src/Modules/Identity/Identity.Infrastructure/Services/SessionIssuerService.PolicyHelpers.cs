using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Infrastructure.Services;

public sealed partial class SessionIssuerService
{
    private int ResolveAccessTokenMinutes(SessionPolicyDto sessionPolicy)
    {
        if (sessionPolicy.AccessTokenExpiryMinutes > 0)
            return sessionPolicy.AccessTokenExpiryMinutes;

        return _jwtService.ExpiryMinutes > 0 ? _jwtService.ExpiryMinutes : 30;
    }

    private DateTime ResolveAccessTokenExpiresAtUtc(
        DateTimeOffset issuedAtOffset,
        int accessMinutes
    )
    {
        var computed = _jwtService.GetAccessTokenExpiresAtUtc(issuedAtOffset, accessMinutes);
        return computed != default
            ? computed
            : issuedAtOffset.UtcDateTime.AddMinutes(accessMinutes);
    }

    private Result<(DateTime RollingExpiresAt, DateTime AbsoluteExpiresAt)> ResolveRefreshWindow(
        SessionPolicyDto sessionPolicy,
        bool staySignedIn,
        bool isImpersonation,
        RefreshToken? replaceToken,
        DateTime nowUtc,
        DateTime? absoluteExpiresAtOverride = null
    )
    {
        if (isImpersonation)
        {
            if (replaceToken is not null)
            {
                var inheritedAbs = replaceToken.AbsoluteExpiresAt ?? replaceToken.ExpiresAt;
                if (inheritedAbs <= nowUtc)
                {
                    return Error.Unauthorized(ErrorCodes.SessionExpired, _l["session.expired"]);
                }

                return (inheritedAbs, inheritedAbs);
            }

            var impCap = nowUtc.AddHours(8);
            return (impCap, impCap);
        }

        var refreshDays =
            sessionPolicy.RefreshTokenExpiryDays > 0
                ? sessionPolicy.RefreshTokenExpiryDays
                : (_jwtService.RefreshExpiryDays > 0 ? _jwtService.RefreshExpiryDays : 7);

        DateTime rollingExpiresAt;
        if (staySignedIn)
        {
            rollingExpiresAt = nowUtc.AddDays(refreshDays);
        }
        else if (sessionPolicy.SessionTimeoutMinutes > 0)
        {
            rollingExpiresAt = nowUtc.AddMinutes(sessionPolicy.SessionTimeoutMinutes);
        }
        else
        {
            rollingExpiresAt = nowUtc.AddHours(24);
        }

        DateTime absoluteMax;
        if (replaceToken is not null)
        {
            if (replaceToken.AbsoluteExpiresAt.HasValue)
            {
                absoluteMax = replaceToken.AbsoluteExpiresAt.Value;
                if (absoluteMax <= nowUtc)
                {
                    return Error.Unauthorized(ErrorCodes.SessionExpired, _l["session.expired"]);
                }
            }
            else
            {
                // Legacy pre-migration refresh rows lack AbsoluteExpiresAt: honor their remaining
                // issuance/expiry window rather than granting another 24h on non-persistent rotation.
                if (staySignedIn)
                {
                    var defaultCeiling = nowUtc.AddDays(Math.Max(refreshDays * 4, 30));
                    absoluteMax =
                        replaceToken.ExpiresAt > defaultCeiling
                            ? replaceToken.ExpiresAt
                            : defaultCeiling;
                }
                else
                {
                    var createdCeiling =
                        replaceToken.CreatedAt != default
                            ? replaceToken.CreatedAt.AddHours(24)
                            : replaceToken.ExpiresAt;
                    absoluteMax =
                        replaceToken.ExpiresAt <= createdCeiling
                            ? replaceToken.ExpiresAt
                            : createdCeiling;
                    if (absoluteMax <= nowUtc)
                    {
                        return Error.Unauthorized(ErrorCodes.SessionExpired, _l["session.expired"]);
                    }
                }
            }
        }
        else if (absoluteExpiresAtOverride.HasValue)
        {
            if (absoluteExpiresAtOverride.Value <= nowUtc)
                return Error.Unauthorized(ErrorCodes.SessionExpired, _l["session.expired"]);
            absoluteMax = absoluteExpiresAtOverride.Value;
        }
        else
        {
            absoluteMax = staySignedIn
                ? nowUtc.AddDays(Math.Max(refreshDays * 4, 30))
                : nowUtc.AddHours(24);
        }

        var effectiveExpiresAt = rollingExpiresAt <= absoluteMax ? rollingExpiresAt : absoluteMax;
        return (effectiveExpiresAt, absoluteMax);
    }

    private async Task PruneConcurrentAdminSessionsAsync(
        Guid adminId,
        SessionPolicyDto sessionPolicy,
        bool isImpersonation,
        bool isRotation,
        bool enforceLimit,
        string? ipAddress,
        int accessTokenMinutes,
        CancellationToken ct
    )
    {
        if (
            isImpersonation
            || isRotation
            || !enforceLimit
            || sessionPolicy.MaxConcurrentSessions is not > 0
        )
            return;

        var active = await _refreshTokenRepository.GetActiveTrackedByAdminIdAsync(adminId, ct);
        await RevokeExcessTrackedSessionsAsync(
            active,
            sessionPolicy.MaxConcurrentSessions.Value,
            ipAddress,
            accessTokenMinutes,
            ct
        );
    }

    private async Task PruneConcurrentUserSessionsAsync(
        Guid userId,
        SessionPolicyDto sessionPolicy,
        bool isRotation,
        bool enforceLimit,
        string? ipAddress,
        int accessTokenMinutes,
        CancellationToken ct
    )
    {
        if (isRotation || !enforceLimit || sessionPolicy.MaxConcurrentSessions is not > 0)
            return;

        var active = await _refreshTokenRepository.GetActiveTrackedByUserIdAsync(userId, ct);
        await RevokeExcessTrackedSessionsAsync(
            active,
            sessionPolicy.MaxConcurrentSessions.Value,
            ipAddress,
            accessTokenMinutes,
            ct
        );
    }

    private async Task RevokeExcessTrackedSessionsAsync(
        List<RefreshToken>? activeOldestFirst,
        int maxConcurrentSessions,
        string? ipAddress,
        int accessTokenMinutes,
        CancellationToken ct
    )
    {
        if (activeOldestFirst is null || activeOldestFirst.Count < maxConcurrentSessions)
            return;

        var jtiLifetime = TimeSpan.FromMinutes(Math.Max(1, accessTokenMinutes));
        var toEvictCount = activeOldestFirst.Count - (maxConcurrentSessions - 1);
        for (var i = 0; i < toEvictCount && i < activeOldestFirst.Count; i++)
        {
            var evicted = activeOldestFirst[i];
            evicted.Revoke("Concurrent session limit exceeded", ipAddress);
            if (_accountRevocationCache is null)
                continue;
            var sessionJti = await _accountRevocationCache.GetSessionJtiAsync(evicted.Id, ct);
            if (!string.IsNullOrWhiteSpace(sessionJti))
                await _accountRevocationCache.MarkJtiRevokedAsync(sessionJti, jtiLifetime, ct);
        }
    }

    private async Task<(
        string? SubscriptionStatus,
        string? GracePhase,
        string? EditionName
    )> ResolveSubscriptionMetadataAsync(Guid? tenantId, CancellationToken ct)
    {
        if (!tenantId.HasValue || _subscriptionStatusProvider is null)
        {
            return (null, null, null);
        }

        var info = await _subscriptionStatusProvider.GetTenantSubscriptionInfoAsync(
            tenantId.Value,
            ct
        );
        return info is null ? (null, null, null) : (info.Status, info.GracePhase, info.EditionName);
    }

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
