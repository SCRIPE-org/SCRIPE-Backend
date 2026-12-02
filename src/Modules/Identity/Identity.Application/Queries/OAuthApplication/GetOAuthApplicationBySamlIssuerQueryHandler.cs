using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.OAuthApplication;

/// <summary>
/// Handler for GetOAuthApplicationBySamlIssuerQuery.
/// </summary>
public sealed class GetOAuthApplicationBySamlIssuerQueryHandler
    : IRequestHandler<
        GetOAuthApplicationBySamlIssuerQuery,
        Result<global::Identity.Domain.Entities.OAuthApplication>
    >
{
    private readonly IOAuthApplicationRepository _repository;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="GetOAuthApplicationBySamlIssuerQueryHandler"/>.
    /// </summary>
    /// <param name="repository">Repository for querying OAuth/SAML application entities.</param>
    /// <param name="localizer">Service for resolving localized messages and error descriptions.</param>
    public GetOAuthApplicationBySamlIssuerQueryHandler(
        IOAuthApplicationRepository repository,
        ILocalizer localizer
    )
    {
        _repository = repository;
        _l = localizer;
    }

    /// <summary>
    /// Handles <see cref="GetOAuthApplicationBySamlIssuerQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<global::Identity.Domain.Entities.OAuthApplication>> Handle(
        GetOAuthApplicationBySamlIssuerQuery request,
        CancellationToken ct
    )
    {
        var app = await _repository.GetBySamlSpEntityIdForAuthorizationAsync(
            request.Issuer,
            request.UserTenantId,
            ct
        );
        if (app == null)
            return Result.Failure<global::Identity.Domain.Entities.OAuthApplication>(
                Error.NotFound("NotFound", _l.NotFound("oauthApplication"))
            );

        return Result.Success(app);
    }
}
