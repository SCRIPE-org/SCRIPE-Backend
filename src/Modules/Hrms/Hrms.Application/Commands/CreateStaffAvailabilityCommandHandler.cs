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
/// Handler for CreateStaffAvailabilityCommand
/// </summary>
public sealed class CreateStaffAvailabilityCommandHandler
    : IRequestHandler<CreateStaffAvailabilityCommand, Result<string>>
{
    private readonly IStaffAvailabilityRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly IStaffReader _staffReader;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public CreateStaffAvailabilityCommandHandler(
        IStaffAvailabilityRepository repository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        IStaffReader staffReader,
        ILocalizer localizer,
        ICurrentUser currentUser
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _staffReader = staffReader;
        _l = localizer;
        _currentUser = currentUser;
    }

    public async Task<Result<string>> Handle(
        CreateStaffAvailabilityCommand request,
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

        var entity = new StaffAvailability
        {
            TenantId = tenantId.Value,
            StaffMemberId = request.StaffMemberId,
            DayOfWeek = request.DayOfWeek,
            StartTime = request.StartTime,
            EndTime = request.EndTime,
            IsAvailable = request.IsAvailable,
        };

        await _repository.AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(entity.Id);
    }
}
