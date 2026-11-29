using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Hrms.Application.Abstractions;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

/// <summary>
/// Handler for UpdateStaffAssignmentCommand
/// </summary>
public sealed class UpdateStaffAssignmentCommandHandler
    : IRequestHandler<UpdateStaffAssignmentCommand, Result>
{
    private readonly IStaffAssignmentRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly IStaffReader _staffReader;
    private readonly IEntityTypeRegistry _entityTypes;
    private readonly IEntityExistenceRegistry _entityExistence;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public UpdateStaffAssignmentCommandHandler(
        IStaffAssignmentRepository repository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        IStaffReader staffReader,
        IEntityTypeRegistry entityTypes,
        IEntityExistenceRegistry entityExistence,
        ILocalizer localizer,
        ICurrentUser currentUser
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _staffReader = staffReader;
        _entityTypes = entityTypes;
        _entityExistence = entityExistence;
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
                _l["entity.invalidId", new { entity = _l.Entity("staffAssignment") }]
            );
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
                _l["entity.invalidId", new { entity = _l.Entity("staffMember") }]
            );
        }

        if (_currentUser.TenantId.HasValue)
        {
            var staffResult = await _staffReader.GetByIdAsync(
                _currentUser.TenantId.Value,
                staffMemberId.Value,
                ct
            );
            if (staffResult.IsFailure)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("staffMember"));
            }
        }

        // F-18, OrganizationUnitId half: re-validated on Update too, not just Create --
        // see OrganizationUnitValidator for the full rationale.
        var organizationUnitId = _idEncryption.TryDecrypt(request.OrganizationUnitId);
        if (organizationUnitId is null || organizationUnitId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("organizationUnit") }]
            );
        }

        if (_currentUser.TenantId.HasValue)
        {
            var exists = await OrganizationUnitValidator.ExistsAsync(
                organizationUnitId.Value,
                _entityTypes,
                _entityExistence,
                _currentUser.EffectiveTenantId,
                ct
            );
            if (!exists)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("organizationUnit"));
            }
        }

        entity.StaffMemberId = request.StaffMemberId;
        entity.OrganizationUnitId = request.OrganizationUnitId;
        entity.AssignmentType = request.AssignmentType;
        entity.ValidFrom = request.ValidFrom;
        entity.ValidTo = request.ValidTo;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
