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

    public GetOAuthApplicationBySamlIssuerQueryHandler(
        IOAuthApplicationRepository repository,
        ILocalizer localizer
    )
    {
        _repository = repository;
        _l = localizer;
    }

    public async Task<Result<global::Identity.Domain.Entities.OAuthApplication>> Handle(
        GetOAuthApplicationBySamlIssuerQuery request,
        CancellationToken ct
    )
    {
        var app = await _repository.GetBySamlSpEntityIdAsync(request.Issuer, ct);
        if (app == null)
            return Result.Failure<global::Identity.Domain.Entities.OAuthApplication>(
                Error.NotFound("NotFound", _l.NotFound("oauthApplication"))
            );

        return Result.Success(app);
    }
}
