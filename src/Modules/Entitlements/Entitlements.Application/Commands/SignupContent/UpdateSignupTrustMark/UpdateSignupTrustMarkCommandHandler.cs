using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.SignupContent.UpdateSignupTrustMark;

public sealed class UpdateSignupTrustMarkCommandHandler
    : IRequestHandler<UpdateSignupTrustMarkCommand, Result>
{
    private readonly ISignupTrustMarkRepository _repo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;

    public UpdateSignupTrustMarkCommandHandler(
        ISignupTrustMarkRepository repo,
        IEntitlementsUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption)
    {
        _repo = repo;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
    }

    public async Task<Result> Handle(UpdateSignupTrustMarkCommand request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
            return Error.Validation("invalid_id", "Invalid trust mark ID.");

        var mark = await _repo.GetByIdAsync(id, ct);
        if (mark is null)
            return Error.NotFound("trust_mark_not_found", "Trust mark not found.");

        if (!Enum.TryParse<TrustMarkKind>(request.Kind, ignoreCase: true, out var kind))
            return Error.Validation("invalid_kind",
                $"Kind must be one of: {string.Join(", ", Enum.GetNames<TrustMarkKind>())}.");

        mark.Kind = kind;
        mark.LabelEn = request.LabelEn.Trim();
        mark.LabelAr = request.LabelAr.Trim();
        mark.IconKey = request.IconKey?.Trim();
        mark.AssetUrl = request.AssetUrl?.Trim();
        mark.IsRealData = request.IsRealData;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
