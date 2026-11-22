using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.SignupContent.DeleteSignupTrustMark;

/// <summary>
/// Executes the business operations for processing the <see cref="DeleteSignupTrustMark"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks to validate rules, update records, and persist changes.
/// </summary>
public sealed class DeleteSignupTrustMarkCommandHandler
    : IRequestHandler<DeleteSignupTrustMarkCommand, Result>
{
    private readonly ISignupTrustMarkRepository _repo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;

    public DeleteSignupTrustMarkCommandHandler(
        ISignupTrustMarkRepository repo,
        IEntitlementsUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption
    )
    {
        _repo = repo;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
    }

    public async Task<Result> Handle(DeleteSignupTrustMarkCommand request, CancellationToken ct)
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return Error.Validation("invalid_id", "Invalid trust mark ID.");
        var id = decryptedId.Value;

        var mark = await _repo.GetByIdAsync(id, ct);
        if (mark is null)
            return Error.NotFound("trust_mark_not_found", "Trust mark not found.");

        if (mark.IsSystem)
            return Error.Conflict(
                "trust_mark_system_protected",
                "System trust marks cannot be deleted."
            );

        mark.IsDeleted = true;
        mark.IsActive = false;
        _repo.Update(mark);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
