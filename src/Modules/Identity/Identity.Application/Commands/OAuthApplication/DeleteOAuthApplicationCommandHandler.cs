using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.OAuthApplication;

/// <summary>
/// Handler for DeleteOAuthApplicationCommand.
/// </summary>
public sealed class DeleteOAuthApplicationCommandHandler
    : ICommandHandler<DeleteOAuthApplicationCommand>
{
    private readonly IOAuthApplicationRepository _repository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public DeleteOAuthApplicationCommandHandler(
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

    public async Task<Result> Handle(DeleteOAuthApplicationCommand request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
            return Result.Failure(Error.NotFound("NotFound", _l.NotFound("oauthApplication")));

        var app = await _repository.GetByIdAsync(id, ct);
        if (app == null)
            return Result.Failure(Error.NotFound("NotFound", _l.NotFound("oauthApplication")));

        _repository.Delete(app);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
