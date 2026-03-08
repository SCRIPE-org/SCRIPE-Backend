using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.OAuthApplication;

/// <summary>
/// Handler for UpdateOAuthApplicationCommand.
/// Partially updates an OAuth application.
/// </summary>
public sealed class UpdateOAuthApplicationCommandHandler
    : ICommandHandler<UpdateOAuthApplicationCommand>
{
    private readonly IOAuthApplicationRepository _repository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public UpdateOAuthApplicationCommandHandler(
        IOAuthApplicationRepository repository,
        IIdentityUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateOAuthApplicationCommand request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
            return Result.Failure(Error.NotFound("NotFound", _l.NotFound("oauthApplication")));

        var app = await _repository.GetByIdAsync(id, ct);
        if (app == null)
            return Result.Failure(Error.NotFound("NotFound", _l.NotFound("oauthApplication")));

        // Partial update
        if (request.DisplayName != null)
            app.DisplayName = request.DisplayName;
        if (request.RedirectUrisJson != null)
            app.RedirectUrisJson = request.RedirectUrisJson;
        if (request.PostLogoutRedirectUrisJson != null)
            app.PostLogoutRedirectUrisJson = request.PostLogoutRedirectUrisJson;
        if (request.AllowedScopes != null)
            app.AllowedScopes = request.AllowedScopes;
        if (request.AllowedGrantTypes != null)
            app.AllowedGrantTypes = request.AllowedGrantTypes;
        if (request.RequireConsent.HasValue)
            app.RequireConsent = request.RequireConsent.Value;
        if (request.RequirePkce.HasValue)
            app.RequirePkce = request.RequirePkce.Value;
        if (request.LogoUri != null)
            app.LogoUri = request.LogoUri;
        if (request.Description != null)
            app.Description = request.Description;
        if (request.AccessTokenLifetimeMinutes.HasValue)
            app.AccessTokenLifetimeMinutes = request.AccessTokenLifetimeMinutes.Value;
        if (request.RefreshTokenLifetimeDays.HasValue)
            app.RefreshTokenLifetimeDays = request.RefreshTokenLifetimeDays.Value;

        _repository.Update(app);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
