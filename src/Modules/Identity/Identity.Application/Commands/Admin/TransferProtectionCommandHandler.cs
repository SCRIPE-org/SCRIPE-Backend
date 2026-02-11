using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Handler for TransferProtectionCommand.
/// Transfers the IsProtected flag from one admin to another.
/// Both admins must be in the same scope (same tenant or both system admins).
/// </summary>
public sealed class TransferProtectionCommandHandler : ICommandHandler<TransferProtectionCommand>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public TransferProtectionCommandHandler(
        IAdminRepository adminRepository,
        IIdEncryptionService idEncryption,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser
    )
    {
        _adminRepository = adminRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(TransferProtectionCommand request, CancellationToken ct)
    {
        // Decrypt IDs
        var fromId = _idEncryption.Decrypt(request.FromAdminId);
        var toId = _idEncryption.Decrypt(request.ToAdminId);

        if (fromId == Guid.Empty || toId == Guid.Empty)
            return Error.Validation("Invalid admin ID(s)");

        if (fromId == toId)
            return Error.Validation("Cannot transfer protection to the same admin");

        // Load both admins
        var fromAdmin = await _adminRepository.GetByIdAsync(fromId, ct);
        var toAdmin = await _adminRepository.GetByIdAsync(toId, ct);

        if (fromAdmin == null)
            return Error.NotFound("Source admin not found");
        if (toAdmin == null)
            return Error.NotFound("Target admin not found");

        // Source must be protected
        if (!fromAdmin.IsProtected)
            return Error.Validation("Source admin is not protected — nothing to transfer");

        // Target must not already be protected
        if (toAdmin.IsProtected)
            return Error.Validation("Target admin is already protected");

        // Both must be in the same scope (same tenant or both system-level)
        if (fromAdmin.TenantId != toAdmin.TenantId)
            return Error.Validation("Both admins must belong to the same tenant");

        // Perform the transfer
        fromAdmin.IsProtected = false;
        toAdmin.IsProtected = true;

        _adminRepository.Update(fromAdmin);
        _adminRepository.Update(toAdmin);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
