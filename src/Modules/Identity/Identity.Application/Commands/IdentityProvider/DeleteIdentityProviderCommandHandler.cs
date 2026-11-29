using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.IdentityProvider;

/// <summary>
/// Handler for DeleteIdentityProviderCommand.
/// </summary>
public sealed class DeleteIdentityProviderCommandHandler
    : IRequestHandler<DeleteIdentityProviderCommand, Result>
{
    private readonly IIdentityProviderRepository _repository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    /// <summary>
    /// Initializes a new instance of the <see cref="DeleteIdentityProviderCommandHandler"/> class.
    /// </summary>
    public DeleteIdentityProviderCommandHandler(
        IIdentityProviderRepository repository,
        IIdentityUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        ICurrentUser currentUser
    )
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _l = localizer;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Handles the delete identity provider operation.
    /// </summary>
    public async Task<Result> Handle(DeleteIdentityProviderCommand request, CancellationToken ct)
    {
        var idDecrypted = _idEncryption.TryDecrypt(request.Id);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
            return Result.Failure(Error.NotFound("NotFound", _l.NotFound("identityProvider")));
        var id = idDecrypted.Value;

        var (scopeAllowed, scopeTenantId) = IdentityProviderScope.Resolve(
            _currentUser,
            request.TargetTenantId
        );
        if (!scopeAllowed)
            return Result.Failure(Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]));

        var provider = await _repository.GetByIdAsync(id, ct);
        if (provider == null || !IdentityProviderScope.OwnsProvider(provider, scopeTenantId))
            return Result.Failure(Error.NotFound("NotFound", _l.NotFound("identityProvider")));

        _repository.Delete(provider);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
