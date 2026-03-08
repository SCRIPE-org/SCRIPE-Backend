using System.Security.Cryptography;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.OAuthApplication;

/// <summary>
/// Handler for RegenerateOAuthSecretCommand.
/// Regenerates the client secret for a confidential OAuth application.
/// Returns the clientId and new plain secret (shown only once).
/// </summary>
public sealed class RegenerateOAuthSecretCommandHandler
    : ICommandHandler<RegenerateOAuthSecretCommand, RegenerateOAuthSecretResult>
{
    private readonly IOAuthApplicationRepository _repository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public RegenerateOAuthSecretCommandHandler(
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

    public async Task<Result<RegenerateOAuthSecretResult>> Handle(
        RegenerateOAuthSecretCommand request,
        CancellationToken ct
    )
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
            return Result.Failure<RegenerateOAuthSecretResult>(
                Error.NotFound("NotFound", _l.NotFound("oauthApplication"))
            );

        var app = await _repository.GetByIdAsync(id, ct);
        if (app == null)
            return Result.Failure<RegenerateOAuthSecretResult>(
                Error.NotFound("NotFound", _l.NotFound("oauthApplication"))
            );

        if (app.ClientType != "confidential")
            return Result.Failure<RegenerateOAuthSecretResult>(
                Error.Validation("InvalidOperation", _l["oauthApplication.publicClientNoSecret"])
            );

        var newSecret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        app.ClientSecretHash = BCrypt.Net.BCrypt.HashPassword(newSecret);

        _repository.Update(app);
        await _unitOfWork.SaveChangesAsync(ct);

        return new RegenerateOAuthSecretResult(app.ClientId, newSecret);
    }
}
