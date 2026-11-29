using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Hrms.Application.Abstractions;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

/// <summary>
/// Handler for CreateStaffAssignmentCommand
/// </summary>
public sealed class CreateStaffAssignmentCommandHandler
    : IRequestHandler<CreateStaffAssignmentCommand, Result<string>>
{
    private readonly IStaffAssignmentRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly IStaffReader _staffReader;
    private readonly IEntityTypeRegistry _entityTypes;
    private readonly IEntityExistenceRegistry _entityExistence;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public CreateStaffAssignmentCommandHandler(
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

    public async Task<Result<string>> Handle(
        CreateStaffAssignmentCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        // F-18: StaffMemberId is a cross-entity reference -- still a plain string, not yet a
        // Guid FK (the full string->Guid migration is a separate, larger work package). Decrypt
        // it and validate it names a real StaffMember belonging to the caller's own tenant via
        // IStaffReader (tenant-scoped, enumeration-safe: a foreign or non-existent id returns the
        // identical NotFound) before trusting it, matching the pattern already established for
        // StaffMember's own IdentityUserId reference (CreateStaffMemberCommandHandler). No tenant
        // context (system-level creation) skips the existence check rather than inventing new
        // behavior for that edge case.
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

        // F-18, OrganizationUnitId half: no type key travels alongside this field (the
        // frontend is a single free-text "Organization Unit" input, never a type-aware
        // picker) and OrganizationCore owns 6 plausible entity types with nothing in the
        // product distinguishing which one is meant -- so accept the id if it exists as
        // ANY of them. See OrganizationUnitValidator for the full rationale.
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

        var entity = new StaffAssignment
        {
            TenantId = tenantId.Value,
            StaffMemberId = request.StaffMemberId,
            OrganizationUnitId = request.OrganizationUnitId,
            AssignmentType = request.AssignmentType,
            ValidFrom = request.ValidFrom,
            ValidTo = request.ValidTo,
        };

        await _repository.AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(entity.Id);
    }
}
