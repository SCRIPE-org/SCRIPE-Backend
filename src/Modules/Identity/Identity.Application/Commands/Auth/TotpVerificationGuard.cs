using System.Globalization;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Microsoft.Extensions.Caching.Distributed;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Shared TOTP verification guard enforcing <c>VerificationWindow(1, 1)</c>,
/// distributed monotonic time-step tracking (<c>auth:totp-step:{principalType}:{id}</c>, 180s TTL),
/// and 180-second persisted code-hash replay protection across all user and customer account TOTP entrypoints.
/// </summary>
public static class TotpVerificationGuard
{
    private const string TfaServiceTypeName = "Identity.Infrastructure.Services.TfaService";
    private static readonly TimeSpan StepRetention = TimeSpan.FromSeconds(180);

    /// <summary>
    /// Verifies an administrator TOTP code and enforces both distributed monotonic time-step progression
    /// and persisted code-hash replay checks without overwriting replay state on rejected codes.
    /// </summary>
    public static Task<TotpVerificationStatus> VerifyAndTrackAdminTotpAsync(
        Identity.Domain.Entities.User admin,
        string? code,
        ITfaService tfaService,
        IDistributedCache? distributedCache,
        CancellationToken ct,
        bool requireEnabled = true
    ) =>
        VerifyAndTrackAsync(
            scope: "admin",
            principalId: admin.Id,
            isTwoFactorEnabled: admin.IsTwoFactorEnabled,
            secret: admin.TwoFactorSecret,
            code: code,
            requireEnabled: requireEnabled,
            checkAndTrackEntityReplay: c => admin.CheckAndTrackTotpReplay(c, tfaService.HashCode),
            tfaService: tfaService,
            distributedCache: distributedCache,
            ct: ct
        );

    /// <summary>
    /// Verifies an end-user TOTP code and enforces both distributed monotonic time-step progression
    /// and persisted code-hash replay checks without overwriting replay state on rejected codes.
    /// </summary>
    public static Task<TotpVerificationStatus> VerifyAndTrackCustomerAccountTotpAsync(
        Identity.Domain.Entities.CustomerAccount user,
        string? code,
        ITfaService tfaService,
        IDistributedCache? distributedCache,
        CancellationToken ct,
        bool requireEnabled = true
    ) =>
        VerifyAndTrackAsync(
            scope: "customer_account",
            principalId: user.Id,
            isTwoFactorEnabled: user.IsTwoFactorEnabled,
            secret: user.TwoFactorSecret,
            code: code,
            requireEnabled: requireEnabled,
            checkAndTrackEntityReplay: c => user.CheckAndTrackTotpReplay(c, tfaService.HashCode),
            tfaService: tfaService,
            distributedCache: distributedCache,
            ct: ct
        );

    private static async Task<TotpVerificationStatus> VerifyAndTrackAsync(
        string scope,
        Guid principalId,
        bool isTwoFactorEnabled,
        string? secret,
        string? code,
        bool requireEnabled,
        Func<string, bool> checkAndTrackEntityReplay,
        ITfaService tfaService,
        IDistributedCache? distributedCache,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrEmpty(secret))
            return TotpVerificationStatus.InvalidCode;

        if (requireEnabled && !isTwoFactorEnabled)
            return TotpVerificationStatus.InvalidCode;

        var trimmed = code.Trim();
        var (verified, matchedStep, hasStep) = VerifyWithStepOrLegacyFallback(
            tfaService,
            secret,
            trimmed
        );
        if (!verified)
            return TotpVerificationStatus.InvalidCode;

        var stepCacheKey = $"auth:totp-step:{scope}:{principalId:N}";
        if (distributedCache is not null && hasStep)
        {
            var rawLastStep = await distributedCache.GetStringAsync(stepCacheKey, ct);
            if (
                long.TryParse(
                    rawLastStep,
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out var lastStep
                )
                && matchedStep <= lastStep
            )
            {
                return TotpVerificationStatus.Replayed;
            }
        }

        if (!checkAndTrackEntityReplay(trimmed))
            return TotpVerificationStatus.Replayed;

        if (distributedCache is not null && hasStep)
        {
            await distributedCache.SetStringAsync(
                stepCacheKey,
                matchedStep.ToString(CultureInfo.InvariantCulture),
                new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = StepRetention,
                },
                ct
            );
        }

        return TotpVerificationStatus.Valid;
    }

    private static (bool Verified, long MatchedStep, bool HasStep) VerifyWithStepOrLegacyFallback(
        ITfaService tfaService,
        string secret,
        string code
    )
    {
        if (tfaService.VerifyCodeWithStep(secret, code, out var matchedStep))
            return (true, matchedStep, matchedStep > 0);

        if (
            !string.Equals(
                tfaService.GetType().FullName,
                TfaServiceTypeName,
                StringComparison.Ordinal
            ) && tfaService.VerifyCode(secret, code)
        )
        {
            return (true, 0, false);
        }

        return (false, 0, false);
    }
}
