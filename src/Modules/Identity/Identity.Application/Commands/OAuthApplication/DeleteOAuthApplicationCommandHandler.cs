using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using OpenIddict.Abstractions;

namespace Identity.Application.Commands.OAuthApplication;

/// <summary>
/// Handler for DeleteOAuthApplicationCommand.
/// </summary>
public sealed class DeleteOAuthApplicationCommandHandler
    : ICommandHandler<DeleteOAuthApplicationCommand>
{
    private readonly IOpenIddictApplicationManager _applicationManager;
    private readonly IOpenIddictAuthorizationManager _authorizationManager;
    private readonly IOpenIddictTokenManager _tokenManager;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly IOAuthApplicationRepository _repository;
    private readonly IIdentityUnitOfWork _unitOfWork;

    public DeleteOAuthApplicationCommandHandler(
        IOpenIddictApplicationManager applicationManager,
        IOpenIddictAuthorizationManager authorizationManager,
        IOpenIddictTokenManager tokenManager,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        IOAuthApplicationRepository repository,
        IIdentityUnitOfWork unitOfWork
    )
    {
        _applicationManager = applicationManager;
        _authorizationManager = authorizationManager;
        _tokenManager = tokenManager;
        _idEncryption = idEncryption;
        _l = localizer;
        _repository = repository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(DeleteOAuthApplicationCommand request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
            return Result.Failure(Error.NotFound("NotFound", _l.NotFound("oauthApplication")));

        var application = await _applicationManager.FindByIdAsync(id.ToString(), ct);
        if (application == null)
            return Result.Failure(Error.NotFound("NotFound", _l.NotFound("oauthApplication")));

        // Revoke all authorizations and tokens BEFORE deleting the application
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

        var customApp = await _repository.GetByIdAsync(id, ct);
        if (customApp != null)
        {
            _repository.Delete(customApp);
        }

        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
