using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Extensions;

public static partial class RateLimitingConfiguration
{
    private static void RegisterAuthRateLimitPolicies(
        RateLimiterOptions options,
        RateLimitingSettings settings
    )
    {
        options.AddPolicy(
            "signup",
            context =>
            {
                var clientIp = ResolveClientIp(context);
                return RateLimitPartition.GetFixedWindowLimiter(
                    $"signup:{clientIp}",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = settings.SignupLimit,
                        Window = TimeSpan.FromHours(1),
                        QueueLimit = 0,
                    }
                );
            }
        );

        options.AddPolicy(
            "signup-status",
            context =>
            {
                var clientIp = ResolveClientIp(context);
                return RateLimitPartition.GetSlidingWindowLimiter(
                    $"signup-status:{clientIp}",
                    _ => new SlidingWindowRateLimiterOptions
                    {
                        PermitLimit = 60,
                        Window = TimeSpan.FromMinutes(1),
                        SegmentsPerWindow = 6,
                        QueueLimit = 0,
                    }
                );
            }
        );

        options.AddPolicy(
            "phone-otp-send",
            context =>
            {
                var clientIp = ResolveClientIp(context);
                return RateLimitPartition.GetFixedWindowLimiter(
                    $"phone-otp:{clientIp}",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = settings.PhoneOtpSendLimit,
                        Window = TimeSpan.FromMinutes(15),
                        QueueLimit = 0,
                    }
                );
            }
        );

        options.AddPolicy(
            "passkey-auth",
            context =>
            {
                var clientIp = ResolveClientIp(context);
                return RateLimitPartition.GetFixedWindowLimiter(
                    $"passkey:{clientIp}",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = settings.PasskeyAuthLimit,
                        Window = TimeSpan.FromMinutes(15),
                        QueueLimit = 0,
                    }
                );
            }
        );

        options.AddPolicy(
            "qr-poll",
            context =>
            {
                var clientIp = ResolveClientIp(context);
                return RateLimitPartition.GetSlidingWindowLimiter(
                    $"qr-poll:{clientIp}",
                    _ => new SlidingWindowRateLimiterOptions
                    {
                        PermitLimit = settings.QrPollLimit,
                        Window = TimeSpan.FromMinutes(1),
                        SegmentsPerWindow = 6,
                        QueueLimit = 0,
                    }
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

                return RateLimitPartition.GetFixedWindowLimiter(
                    $"password-reset:{endpointKey}:{clientIp}",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = permitLimit,
                        Window = TimeSpan.FromMinutes(windowMinutes),
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = 0,
                    }
                );
            }
        );

        options.AddPolicy(
            "token-refresh",
            context =>
            {
                var clientIp = ResolveClientIp(context);
                var permitLimit = settings.TokenRefreshLimit > 0 ? settings.TokenRefreshLimit : 20;

                return RateLimitPartition.GetSlidingWindowLimiter(
                    $"token-refresh:{clientIp}",
                    _ => new SlidingWindowRateLimiterOptions
                    {
                        PermitLimit = permitLimit,
                        Window = TimeSpan.FromMinutes(1),
                        SegmentsPerWindow = 4,
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = 0,
                    }
                );
            }
        );

        options.AddPolicy(
            "public-discovery",
            context =>
            {
                var clientIp = ResolveClientIp(context);
                var endpointKey = (context.Request.Path.Value ?? "unknown")
                    .TrimEnd('/')
                    .ToLowerInvariant();
                var permitLimit =
                    settings.PublicDiscoveryLimit > 0 ? settings.PublicDiscoveryLimit : 60;

                return RateLimitPartition.GetSlidingWindowLimiter(
                    $"public-discovery:{endpointKey}:{clientIp}",
                    _ => new SlidingWindowRateLimiterOptions
                    {
                        PermitLimit = permitLimit,
                        Window = TimeSpan.FromMinutes(1),
                        SegmentsPerWindow = 6,
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = 0,
                    }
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

                return RateLimitPartition.GetFixedWindowLimiter(
                    $"account-setup:{endpointKey}:{clientIp}",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = permitLimit,
                        Window = TimeSpan.FromMinutes(windowMinutes),
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = 0,
                    }
                );
            }
        );
    }
}
