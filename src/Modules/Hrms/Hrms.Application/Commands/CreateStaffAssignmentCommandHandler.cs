using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using Hrms.Application.Abstractions;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

/// <summary>
/// Handler for CreateStaffAssignmentCommand
/// </summary>
public sealed class CreateStaffAssignmentCommandHandler : IRequestHandler<CreateStaffAssignmentCommand, Result<string>>
{
    private readonly IStaffAssignmentRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly IStaffReader _staffReader;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public CreateStaffAssignmentCommandHandler(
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

    public async Task<Result<string>> Handle(CreateStaffAssignmentCommand request, CancellationToken ct)
    {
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

        // NOTE (F-18, OrganizationUnitId half -- intentionally NOT validated here): unlike
        // StaffMemberId, there is no "OrganizationUnit" aggregate or cross-module reader
        // anywhere in the codebase to validate this against. OrganizationCore owns several
        // plausible candidates (Department, BusinessUnit, Branch, Team, Site) but only Site
        // has a reader (ISiteReader), and which of those "Organization Unit" is actually
        // meant to mean is an unresolved product/architecture decision, not something this
        // fix should guess at. Building a new cross-module reader also means touching
        // OrganizationCore, outside this module's ownership. Left as an unvalidated string
        // pending that decision -- tracked as a follow-up, not silently dropped.
        var entity = new StaffAssignment
        {
            TenantId = _currentUser.TenantId,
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
