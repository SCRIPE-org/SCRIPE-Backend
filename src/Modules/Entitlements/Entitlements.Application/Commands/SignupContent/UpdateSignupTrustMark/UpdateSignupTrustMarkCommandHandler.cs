using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.SignupContent;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.SignupContent.UpdateSignupTrustMark;

/// <summary>
/// Executes the business operations for processing the <see cref="UpdateSignupTrustMark"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class UpdateSignupTrustMarkCommandHandler
    : IRequestHandler<UpdateSignupTrustMarkCommand, Result>
{
    private readonly ISignupTrustMarkRepository _repo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;

    public UpdateSignupTrustMarkCommandHandler(
        ISignupTrustMarkRepository repo,
        IEntitlementsUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption
    )
    {
        _repo = repo;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
    }

    public async Task<Result> Handle(UpdateSignupTrustMarkCommand request, CancellationToken ct)
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return Error.Validation("invalid_id", "Invalid trust mark ID.");
        var id = decryptedId.Value;

        var mark = await _repo.GetByIdAsync(id, ct);
        if (mark is null)
            return Error.NotFound("trust_mark_not_found", "Trust mark not found.");

        if (!Enum.TryParse<TrustMarkKind>(request.Kind, ignoreCase: true, out var kind))
            return Error.Validation(
                "invalid_kind",
                $"Kind must be one of: {string.Join(", ", Enum.GetNames<TrustMarkKind>())}."
            );

        var labelEn = SignupContentValidation.RequiredText(
            request.LabelEn,
            "trust_mark_label_en",
            160
        );
        if (labelEn.IsFailure)
            return Result.Failure(labelEn.Error);

        var labelAr = SignupContentValidation.RequiredText(
            request.LabelAr,
            "trust_mark_label_ar",
            160
        );
        if (labelAr.IsFailure)
            return Result.Failure(labelAr.Error);

        var iconKey = SignupContentValidation.OptionalText(
            request.IconKey,
            "trust_mark_icon_key",
            80
        );
        if (iconKey.IsFailure)
            return Result.Failure(iconKey.Error);

        var assetUrl = SignupContentValidation.OptionalAssetUrl(request.AssetUrl);
        if (assetUrl.IsFailure)
            return Result.Failure(assetUrl.Error);

        mark.Kind = kind;
        mark.LabelEn = labelEn.Value;
        mark.LabelAr = labelAr.Value;
        mark.IconKey = iconKey.Value;
        mark.AssetUrl = assetUrl.Value;
        mark.IsRealData = request.IsRealData;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
