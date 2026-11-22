using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Abstractions;

namespace Core.Application.Features.Email.Queries;

/// <summary>
/// Represents the GetSentEmailByIdQueryHandler type.
/// </summary>
public sealed class GetSentEmailByIdQueryHandler
    : IRequestHandler<GetSentEmailByIdQuery, Result<SentEmailResponse>>
{
    private readonly ISentEmailLogRepository _repo;
    private readonly IIdEncryptionService _idEncryption;

    public GetSentEmailByIdQueryHandler(
        ISentEmailLogRepository repo,
        IIdEncryptionService idEncryption
    )
    {
        _repo = repo;
        _idEncryption = idEncryption;
    }

    public async Task<Result<SentEmailResponse>> Handle(
        GetSentEmailByIdQuery request,
        CancellationToken cancellationToken
    )
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null)
            return Error.Validation("Invalid email ID.");

        var email = await _repo.GetByIdAsync(decryptedId.Value, cancellationToken);
        if (email == null)
            return Error.NotFound("Sent email not found.");

        return email.MapToResponse(_idEncryption);
    }
}
