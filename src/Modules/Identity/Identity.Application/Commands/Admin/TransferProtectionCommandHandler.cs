using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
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
    private readonly ILocalizer _l;

    public TransferProtectionCommandHandler(
        IAdminRepository adminRepository,
        IIdEncryptionService idEncryption,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _adminRepository = adminRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result> Handle(TransferProtectionCommand request, CancellationToken ct)
    {
        // Decrypt IDs
        var fromId = _idEncryption.Decrypt(request.FromAdminId);
        var toId = _idEncryption.Decrypt(request.ToAdminId);

        if (fromId == Guid.Empty || toId == Guid.Empty)
            return Error.Validation(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("admin") }]
            );

        if (fromId == toId)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["validation.invalidValue", new { field = _l.Entity("admin") }]
            );

        // Load both admins
        var fromAdmin = await _adminRepository.GetByIdAsync(fromId, ct);
        var toAdmin = await _adminRepository.GetByIdAsync(toId, ct);

        if (fromAdmin == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        if (toAdmin == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

        // Source must be protected
        if (!fromAdmin.IsProtected)
            return Error.Validation(
                ErrorCodes.AdminProtected,
                _l["admin.cannotDeactivateProtected"]
            );

        // Target must not already be protected
        if (toAdmin.IsProtected)
            return Error.Validation(
                ErrorCodes.AlreadyExists,
                _l["entity.alreadyExists", new { entity = _l.Entity("admin") }]
            );

        // Both must be in the same scope (same tenant or both system-level)
        if (fromAdmin.TenantId != toAdmin.TenantId)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["role.fallbackMustBeSameTenant"]
            );

        // Perform the transfer
        fromAdmin.IsProtected = false;
        toAdmin.IsProtected = true;

        _adminRepository.Update(fromAdmin);
        _adminRepository.Update(toAdmin);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
