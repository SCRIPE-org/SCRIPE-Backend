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

    /// <summary>
    /// Initializes a new instance of the <see cref="DeleteIdentityProviderCommandHandler"/> class.
    /// </summary>
    public DeleteIdentityProviderCommandHandler(
        IIdentityProviderRepository repository,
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

    /// <summary>
    /// Handles the delete identity provider operation.
    /// </summary>
    public async Task<Result> Handle(DeleteIdentityProviderCommand request, CancellationToken ct)
    {
        var idDecrypted = _idEncryption.TryDecrypt(request.Id);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
            return Result.Failure(Error.NotFound("NotFound", _l.NotFound("identityProvider")));
        var id = idDecrypted.Value;

        var provider = await _repository.GetByIdAsync(id, ct);
        if (provider == null)
            return Result.Failure(Error.NotFound("NotFound", _l.NotFound("identityProvider")));

        _repository.Delete(provider);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
