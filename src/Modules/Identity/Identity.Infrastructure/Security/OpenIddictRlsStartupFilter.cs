using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Identity.Infrastructure.Security;

/// <summary>
/// Wraps OpenIddict server protocol endpoints (<c>/connect/*</c> and <c>/.well-known/*</c>) in a
/// narrow <see cref="RlsElevationReason.PreAuthLookup"/> scope so OpenIddict's EF Core stores
/// (<c>OpenIddictEntityFrameworkCoreApplication</c>, <c>Authorization</c>, <c>Token</c>, which are
/// classified as <see cref="RlsTableTier.PlatformOnly"/>) execute cleanly across pre-controller
/// request validation, controller handling, and post-controller token/authorization issuance
/// without elevating any <c>/api/*</c> tenant routes.
/// </summary>
public sealed class OpenIddictRlsStartupFilter : IStartupFilter
{
    private static readonly PathString ConnectPrefix = new("/connect");
    private static readonly PathString WellKnownPrefix = new("/.well-known");

    /// <inheritdoc />
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
    {
        return app =>
        {
            app.Use(
                async (context, nextMiddleware) =>
                {
                    if (!IsOpenIddictProtocolPath(context.Request.Path))
                    {
                        await nextMiddleware();
                        return;
                    }

                    var rlsElevation =
                        context.RequestServices.GetService<IRlsElevationScope>();
                    using var rlsScope = rlsElevation?.Begin(
                        RlsElevationReason.PreAuthLookup,
                        "OpenIddictServerEndpoint"
                    );
                    await nextMiddleware();
                }
            );

            next(app);
        };
    }

    internal static bool IsOpenIddictProtocolPath(PathString path) =>
        path.StartsWithSegments(ConnectPrefix, StringComparison.OrdinalIgnoreCase)
        || path.StartsWithSegments(WellKnownPrefix, StringComparison.OrdinalIgnoreCase);
}
