using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Identity.Application.Abstractions;

namespace Identity.Application.Behaviors;

/// <summary>
/// AstraFlow pipeline behavior that opens a narrow, request-scoped
/// <see cref="RlsElevationReason.PreAuthLookup"/> elevation strictly for unauthenticated
/// requests opting in via <see cref="IPreAuthRlsRequest"/>.
/// </summary>
public sealed class PreAuthRlsElevationBehavior<TRequest, TResponse>(
    IRlsElevationScope? rlsElevation = null,
    ICurrentUser? currentUser = null
) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    /// <summary>
    /// Wraps explicitly opted-in unauthenticated pre-authentication requests in a scoped
    /// <see cref="RlsElevationReason.PreAuthLookup"/> elevation frame.
    /// Authenticated callers are never blanket-elevated by this behavior; dual-use token
    /// refresh/logout and public-branding handlers apply narrow, validated handler-level scopes.
    /// </summary>
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken ct
    )
    {
        if (request is not IPreAuthRlsRequest || currentUser?.IsAuthenticated == true)
            return await next();

        using var rlsScope = rlsElevation?.Begin(
            RlsElevationReason.PreAuthLookup,
            $"PreAuth.{typeof(TRequest).Name}"
        );
        return await next();
    }
}
