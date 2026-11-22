using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Hrms.Application.Abstractions;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

/// <summary>
/// Handler for UpdateStaffAvailabilityCommand
/// </summary>
public sealed class UpdateStaffAvailabilityCommandHandler
    : IRequestHandler<UpdateStaffAvailabilityCommand, Result>
{
    private readonly IStaffAvailabilityRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly IStaffReader _staffReader;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public UpdateStaffAvailabilityCommandHandler(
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

    public async Task<Result> Handle(UpdateStaffAvailabilityCommand request, CancellationToken ct)
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("staffAvailability") }]
            );
        }
        var id = decrypted.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("staffAvailability"));
        }

        // F-18: see CreateStaffAvailabilityCommandHandler for the full rationale --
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

        entity.StaffMemberId = request.StaffMemberId;
        entity.DayOfWeek = request.DayOfWeek;
        entity.StartTime = request.StartTime;
        entity.EndTime = request.EndTime;
        entity.IsAvailable = request.IsAvailable;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
