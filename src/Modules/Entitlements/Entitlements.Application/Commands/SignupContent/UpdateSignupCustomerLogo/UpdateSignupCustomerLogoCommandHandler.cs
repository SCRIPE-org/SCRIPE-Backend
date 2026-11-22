using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.SignupContent;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.SignupContent.UpdateSignupCustomerLogo;

/// <summary>
/// Executes the business operations for processing the <see cref="UpdateSignupCustomerLogo"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks to validate rules, update records, and persist changes.
/// </summary>
public sealed class UpdateSignupCustomerLogoCommandHandler
    : IRequestHandler<UpdateSignupCustomerLogoCommand, Result>
{
    private readonly ISignupCustomerLogoRepository _repo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;

    public UpdateSignupCustomerLogoCommandHandler(
        ISignupCustomerLogoRepository repo,
        IEntitlementsUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption
    )
    {
        _repo = repo;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
    }

    public async Task<Result> Handle(UpdateSignupCustomerLogoCommand request, CancellationToken ct)
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return Error.Validation("invalid_id", "Invalid logo ID.");
        var id = decryptedId.Value;

        var logo = await _repo.GetByIdAsync(id, ct);
        if (logo is null)
            return Error.NotFound("logo_not_found", "Customer logo not found.");

        var name = SignupContentValidation.RequiredText(request.Name, "logo_name", 160);
        if (name.IsFailure)
            return Result.Failure(name.Error);

        var assetUrl = SignupContentValidation.RequiredAssetUrl(request.AssetUrl);
        if (assetUrl.IsFailure)
            return Result.Failure(assetUrl.Error);

        logo.Name = name.Value;
        logo.AssetUrl = assetUrl.Value;
        logo.IsRealData = request.IsRealData;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
