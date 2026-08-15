using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.SignupContent.DeleteSignupCustomerLogo;

/// <summary>
/// Executes the business operations for processing the <see cref="DeleteSignupCustomerLogo"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks to validate rules, update records, and persist changes.
/// </summary>
public sealed class DeleteSignupCustomerLogoCommandHandler
    : IRequestHandler<DeleteSignupCustomerLogoCommand, Result>
{
    private readonly ISignupCustomerLogoRepository _repo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;

    public DeleteSignupCustomerLogoCommandHandler(
        ISignupCustomerLogoRepository repo,
        IEntitlementsUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption)
    {
        _repo = repo;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
    }

    public async Task<Result> Handle(DeleteSignupCustomerLogoCommand request, CancellationToken ct)
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return Error.Validation("invalid_id", "Invalid logo ID.");
        var id = decryptedId.Value;

        var logo = await _repo.GetByIdAsync(id, ct);
        if (logo is null)
            return Error.NotFound("logo_not_found", "Customer logo not found.");

        if (logo.IsSystem)
            return Error.Conflict("logo_system_protected",
                "System logos cannot be deleted.");

        logo.IsDeleted = true;
        logo.IsActive = false;
        _repo.Update(logo);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
