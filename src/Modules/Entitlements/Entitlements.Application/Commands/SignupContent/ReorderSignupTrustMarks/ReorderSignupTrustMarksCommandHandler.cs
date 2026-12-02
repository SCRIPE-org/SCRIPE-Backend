using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.SignupContent.ReorderSignupTrustMarks;

/// <summary>
/// Executes the business operations for processing the <see cref="ReorderSignupTrustMarks"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks to validate rules, update records, and persist changes.
/// </summary>
public sealed class ReorderSignupTrustMarksCommandHandler
    : IRequestHandler<ReorderSignupTrustMarksCommand, Result>
{
    private readonly ISignupTrustMarkRepository _repo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;

    public ReorderSignupTrustMarksCommandHandler(
        ISignupTrustMarkRepository repo,
        IEntitlementsUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption
    )
    {
        _repo = repo;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
    }

    public async Task<Result> Handle(ReorderSignupTrustMarksCommand request, CancellationToken ct)
    {
        for (var i = 0; i < request.OrderedIds.Count; i++)
        {
            var id = _idEncryption.TryDecrypt(request.OrderedIds[i]);
            if (id is null || id == Guid.Empty)
                continue;

            var mark = await _repo.GetByIdAsync(id.Value, ct);
            if (mark is null)
                continue;

            mark.SortOrder = i;
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
