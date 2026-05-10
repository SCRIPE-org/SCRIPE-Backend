using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Core.Domain.Abstractions;

namespace Core.Application.Features.Email.Queries;

public sealed class GetSentEmailByIdQueryHandler
    : IQueryHandler<GetSentEmailByIdQuery, SentEmailResponse>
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
        CancellationToken ct
    )
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null)
            return Error.Validation("Invalid email ID.");

        var email = await _repo.GetByIdAsync(decryptedId.Value, ct);
        if (email == null)
            return Error.NotFound("Sent email not found.");

        return email.MapToResponse(_idEncryption);
    }
}
