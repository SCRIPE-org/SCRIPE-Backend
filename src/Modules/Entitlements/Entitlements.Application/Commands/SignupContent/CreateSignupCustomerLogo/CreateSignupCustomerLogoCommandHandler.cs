using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.SignupContent;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.SignupContent.CreateSignupCustomerLogo;

/// <summary>
/// Executes the business operations for processing the <see cref="CreateSignupCustomerLogo"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks to validate rules, update records, and persist changes.
/// </summary>
public sealed class CreateSignupCustomerLogoCommandHandler
    : IRequestHandler<CreateSignupCustomerLogoCommand, Result<string>>
{
    private readonly ISignupCustomerLogoRepository _repo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;

    public CreateSignupCustomerLogoCommandHandler(
        ISignupCustomerLogoRepository repo,
        IEntitlementsUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption
    )
    {
        _repo = repo;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
    }

    public async Task<Result<string>> Handle(
        CreateSignupCustomerLogoCommand request,
        CancellationToken ct
    )
    {
        var key = SignupContentValidation.RequiredText(request.Key, "logo_key", 80);
        if (key.IsFailure)
            return Result.Failure<string>(key.Error);

        var name = SignupContentValidation.RequiredText(request.Name, "logo_name", 160);
        if (name.IsFailure)
            return Result.Failure<string>(name.Error);

        var assetUrl = SignupContentValidation.RequiredAssetUrl(request.AssetUrl);
        if (assetUrl.IsFailure)
            return Result.Failure<string>(assetUrl.Error);

        var normalizedKey = key.Value.ToLowerInvariant();
        var existing = await _repo.GetByKeyAsync(normalizedKey, ct);
        if (existing is not null)
            return Error.Conflict(
                "logo_key_exists",
                $"A customer logo with key '{request.Key}' already exists."
            );

        var currentMax = (await _repo.GetActiveAsync(realDataOnly: false, ct))
            .Select(l => l.SortOrder)
            .DefaultIfEmpty(0)
            .Max();

        var logo = new SignupCustomerLogo
        {
            Id = Guid.NewGuid(),
            Key = normalizedKey,
            Name = name.Value,
            AssetUrl = assetUrl.Value,
            SortOrder = currentMax + 10,
            IsSystem = false,
            IsRealData = request.IsRealData,
        };

        await _repo.AddAsync(logo, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result<string>.Success(_idEncryption.Encrypt(logo.Id));
    }
}
