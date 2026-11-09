using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.SignupContent;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.SignupContent.CreateSignupTrustMark;

/// <summary>
/// Executes the business operations for processing the <see cref="CreateSignupTrustMark"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class CreateSignupTrustMarkCommandHandler
    : IRequestHandler<CreateSignupTrustMarkCommand, Result<string>>
{
    private readonly ISignupTrustMarkRepository _repo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;

    public CreateSignupTrustMarkCommandHandler(
        ISignupTrustMarkRepository repo,
        IEntitlementsUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption
    )
    {
        _repo = repo;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
    }

    public async Task<Result<string>> Handle(
        CreateSignupTrustMarkCommand request,
        CancellationToken ct
    )
    {
        var key = SignupContentValidation.RequiredText(request.Key, "trust_mark_key", 80);
        if (key.IsFailure)
            return Result.Failure<string>(key.Error);

        var labelEn = SignupContentValidation.RequiredText(
            request.LabelEn,
            "trust_mark_label_en",
            160
        );
        if (labelEn.IsFailure)
            return Result.Failure<string>(labelEn.Error);

        var labelAr = SignupContentValidation.RequiredText(
            request.LabelAr,
            "trust_mark_label_ar",
            160
        );
        if (labelAr.IsFailure)
            return Result.Failure<string>(labelAr.Error);

        var iconKey = SignupContentValidation.OptionalText(
            request.IconKey,
            "trust_mark_icon_key",
            80
        );
        if (iconKey.IsFailure)
            return Result.Failure<string>(iconKey.Error);

        var assetUrl = SignupContentValidation.OptionalAssetUrl(request.AssetUrl);
        if (assetUrl.IsFailure)
            return Result.Failure<string>(assetUrl.Error);

        var normalizedKey = key.Value.ToLowerInvariant();
        var existing = await _repo.GetByKeyAsync(normalizedKey, ct);
        if (existing is not null)
            return Error.Conflict(
                "trust_mark_key_exists",
                $"A trust mark with key '{request.Key}' already exists."
            );

        if (!Enum.TryParse<TrustMarkKind>(request.Kind, ignoreCase: true, out var kind))
            return Error.Validation(
                "invalid_kind",
                $"Kind must be one of: {string.Join(", ", Enum.GetNames<TrustMarkKind>())}."
            );

        var currentMax = (await _repo.GetActiveAsync(realDataOnly: false, ct))
            .Select(t => t.SortOrder)
            .DefaultIfEmpty(0)
            .Max();

        var mark = new SignupTrustMark
        {
            Id = Guid.NewGuid(),
            Key = normalizedKey,
            Kind = kind,
            LabelEn = labelEn.Value,
            LabelAr = labelAr.Value,
            IconKey = iconKey.Value,
            AssetUrl = assetUrl.Value,
            SortOrder = currentMax + 10,
            IsSystem = false,
            IsRealData = request.IsRealData,
        };

        await _repo.AddAsync(mark, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result<string>.Success(_idEncryption.Encrypt(mark.Id));
    }
}
