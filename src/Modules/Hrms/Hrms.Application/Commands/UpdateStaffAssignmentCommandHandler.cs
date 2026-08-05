using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using Hrms.Application.Abstractions;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

/// <summary>
/// Handler for UpdateStaffAssignmentCommand
/// </summary>
public sealed class UpdateStaffAssignmentCommandHandler : IRequestHandler<UpdateStaffAssignmentCommand, Result>
{
    private readonly IStaffAssignmentRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly IStaffReader _staffReader;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public UpdateStaffAssignmentCommandHandler(
        IStaffAssignmentRepository repository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        IStaffReader staffReader,
        ILocalizer localizer,
        ICurrentUser currentUser)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _staffReader = staffReader;
        _l = localizer;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(UpdateStaffAssignmentCommand request, CancellationToken ct)
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("staffAssignment") }]);
        }
        var id = decrypted.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("staffAssignment"));
        }

        // F-18: see CreateStaffAssignmentCommandHandler for the full rationale --
        // StaffMemberId reassignment must be re-validated on Update too, not just Create.
        var staffMemberId = _idEncryption.TryDecrypt(request.StaffMemberId);
        if (staffMemberId is null || staffMemberId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("staffMember") }]);
        }

        if (_currentUser.TenantId.HasValue)
        {
            var staffResult = await _staffReader.GetByIdAsync(_currentUser.TenantId.Value, staffMemberId.Value, ct);
            if (staffResult.IsFailure)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("staffMember"));
            }
        }

        // NOTE (F-18, OrganizationUnitId half): intentionally not validated here either --
        // see CreateStaffAssignmentCommandHandler's NOTE for the full rationale (no
        // OrganizationUnit reader exists anywhere in the codebase; which OrganizationCore
        // aggregate it should map to is an unresolved product decision outside this
        // module's ownership).
        entity.StaffMemberId = request.StaffMemberId;
        entity.OrganizationUnitId = request.OrganizationUnitId;
        entity.AssignmentType = request.AssignmentType;
        entity.ValidFrom = request.ValidFrom;
        entity.ValidTo = request.ValidTo;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}