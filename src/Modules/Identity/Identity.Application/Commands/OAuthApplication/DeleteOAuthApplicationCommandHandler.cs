using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using OpenIddict.Abstractions;

namespace Identity.Application.Commands.OAuthApplication;

/// <summary>
/// Handler for DeleteOAuthApplicationCommand.
/// </summary>
public sealed class DeleteOAuthApplicationCommandHandler
    : IRequestHandler<DeleteOAuthApplicationCommand, Result>
{
    private readonly IOpenIddictApplicationManager _applicationManager;
    private readonly IOpenIddictAuthorizationManager _authorizationManager;
    private readonly IOpenIddictTokenManager _tokenManager;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly IOAuthApplicationRepository _repository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>
    /// Initializes a new instance of the <see cref="DeleteOAuthApplicationCommandHandler"/> class.
    /// </summary>
    public DeleteOAuthApplicationCommandHandler(
        IOpenIddictApplicationManager applicationManager,
        IOpenIddictAuthorizationManager authorizationManager,
        IOpenIddictTokenManager tokenManager,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        IOAuthApplicationRepository repository,
        IIdentityUnitOfWork unitOfWork,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _applicationManager = applicationManager;
        _authorizationManager = authorizationManager;
        _tokenManager = tokenManager;
        _idEncryption = idEncryption;
        _l = localizer;
        _repository = repository;
        _unitOfWork = unitOfWork;
        _rlsElevation = rlsElevation;
    }

    /// <summary>
    /// Handles the delete o auth application operation.
    /// </summary>
    public async Task<Result> Handle(DeleteOAuthApplicationCommand request, CancellationToken ct)
    {
        var idDecrypted = _idEncryption.TryDecrypt(request.Id);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
            return Result.Failure(Error.NotFound("NotFound", _l.NotFound("oauthApplication")));
        var id = idDecrypted.Value;

        // Tenant-ownership guard MUST run before touching OpenIddict's own store: OpenIddict's
        // application manager has no tenant column of its own (the tenant tag lives only inside
        // an opaque JSON Properties blob, invisible to BaseDbContext's tenant filter), so
        // FindByIdAsync/DeleteAsync below would otherwise permanently delete ANY tenant's live
        // OAuth application and revoke all its tokens/authorizations -- our own mirror table IS
        // correctly tenant-filtered and must gate the whole operation, not just its own row.
        var customApp = await _repository.GetByIdAsync(id, ct);
        if (customApp == null)
            return Result.Failure(Error.NotFound("NotFound", _l.NotFound("oauthApplication")));

        // OpenIddict's EF Core stores are classified as PlatformOnly. Elevate ONLY after
        // tenant ownership on customApp has been verified above.
        using (
            _rlsElevation?.Begin(
                RlsElevationReason.PlatformCrossTenant,
                "DeleteOAuthApplication.OpenIddictStore"
            )
        )
        {
            var application = await _applicationManager.FindByIdAsync(id.ToString(), ct);
            if (application == null)
                return Result.Failure(Error.NotFound("NotFound", _l.NotFound("oauthApplication")));

            var appId = await _applicationManager.GetIdAsync(application, ct);
            if (!string.IsNullOrEmpty(appId))
            {
                await foreach (
                    var authorization in _authorizationManager.FindByApplicationIdAsync(appId, ct)
                )
                {
                    await _authorizationManager.DeleteAsync(authorization, ct);
                }
                await foreach (var token in _tokenManager.FindByApplicationIdAsync(appId, ct))
                {
                    await _tokenManager.DeleteAsync(token, ct);
                }
            }

            await _applicationManager.DeleteAsync(application, ct);
        }

        _repository.Delete(customApp);

        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
