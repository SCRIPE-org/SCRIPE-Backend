using System.Threading.RateLimiting;
using API.Security;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;

namespace API.Extensions;

public static partial class RateLimitingConfiguration
{
    private static void RegisterAuthRateLimitPolicies(
        RateLimiterOptions options,
        RateLimitingSettings settings,
        IRateLimitCounterStore store
    )
    {
        options.AddPolicy(
            "signup",
            context =>
            {
                var clientIp = ResolveClientIp(context);
                return CreateDistributedPartition(
                    store,
                    $"signup:{clientIp}",
                    settings.SignupLimit,
                    TimeSpan.FromHours(1),
                    slidingWindow: false
                );
            }
        );

        options.AddPolicy(
            "signup-status",
            context =>
            {
                var clientIp = ResolveClientIp(context);
                return CreateDistributedPartition(
                    store,
                    $"signup-status:{clientIp}",
                    60,
                    TimeSpan.FromMinutes(1),
                    slidingWindow: true
                );
            }
        );

        options.AddPolicy(
            "phone-otp-send",
            context =>
            {
                var clientIp = ResolveClientIp(context);
                return CreateDistributedPartition(
                    store,
                    $"phone-otp:{clientIp}",
                    settings.PhoneOtpSendLimit,
                    TimeSpan.FromMinutes(15),
                    slidingWindow: false
                );
            }
        );

        options.AddPolicy(
            "passkey-auth",
            context =>
            {
                var clientIp = ResolveClientIp(context);
                return CreateDistributedPartition(
                    store,
                    $"passkey:{clientIp}",
                    settings.PasskeyAuthLimit,
                    TimeSpan.FromMinutes(15),
                    slidingWindow: false
                );
            }
        );

        options.AddPolicy(
            "qr-poll",
            context =>
            {
                var clientIp = ResolveClientIp(context);
                return CreateDistributedPartition(
                    store,
                    $"qr-poll:{clientIp}",
                    settings.QrPollLimit,
                    TimeSpan.FromMinutes(1),
                    slidingWindow: true
                );
            }
        );

        options.AddPolicy(
            "password-reset",
            context =>
            {
                var clientIp = ResolveClientIp(context);
                var endpointKey = (context.Request.Path.Value ?? "unknown")
                    .TrimEnd('/')
                    .ToLowerInvariant();
                var permitLimit = settings.PasswordResetLimit > 0 ? settings.PasswordResetLimit : 5;
                var windowMinutes =
                    settings.PasswordResetWindowMinutes > 0
                        ? settings.PasswordResetWindowMinutes
                        : 15;

                return CreateDistributedPartition(
                    store,
                    $"password-reset:{endpointKey}:{clientIp}",
                    permitLimit,
                    TimeSpan.FromMinutes(windowMinutes),
                    slidingWindow: false
                );
            }
        );

        options.AddPolicy(
            "token-refresh",
            context =>
            {
                var clientIp = ResolveClientIp(context);
                var permitLimit = settings.TokenRefreshLimit > 0 ? settings.TokenRefreshLimit : 20;

                return CreateDistributedPartition(
                    store,
                    $"token-refresh:{clientIp}",
                    permitLimit,
                    TimeSpan.FromMinutes(1),
                    slidingWindow: true
                );
            }
        );

        options.AddPolicy(
            "public-discovery",
            context =>
            {
                var clientIp = ResolveClientIp(context);
                var endpointKey = (
                    (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText
                    ?? context.Request.Path.Value
                    ?? "unknown"
                )
                    .TrimEnd('/')
                    .ToLowerInvariant();
                var permitLimit =
                    settings.PublicDiscoveryLimit > 0 ? settings.PublicDiscoveryLimit : 60;

                return CreateDistributedPartition(
                    store,
                    $"public-discovery:{endpointKey}:{clientIp}",
                    permitLimit,
                    TimeSpan.FromMinutes(1),
                    slidingWindow: true
                );
            }
        );

        options.AddPolicy(
            "account-setup",
            context =>
            {
                var clientIp = ResolveClientIp(context);
                var endpointKey = (context.Request.Path.Value ?? "unknown")
                    .TrimEnd('/')
                    .ToLowerInvariant();
                var permitLimit =
                    settings.AccountSetupLimit > 0 ? settings.AccountSetupLimit : 20;
                var windowMinutes =
                    settings.AccountSetupWindowMinutes > 0
                        ? settings.AccountSetupWindowMinutes
                        : 5;

                return CreateDistributedPartition(
                    store,
                    $"account-setup:{endpointKey}:{clientIp}",
                    permitLimit,
                    TimeSpan.FromMinutes(windowMinutes),
                    slidingWindow: false
                );
            }
        );
    }
}
