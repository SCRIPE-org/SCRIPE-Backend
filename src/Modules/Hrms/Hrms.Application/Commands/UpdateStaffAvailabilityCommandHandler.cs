using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Hrms.Application.Abstractions;
using Hrms.Application.Services;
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
    private readonly IStaffMemberRepository? _staffRepository;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public UpdateStaffAvailabilityCommandHandler(
        IStaffAvailabilityRepository repository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        IStaffReader staffReader,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IStaffMemberRepository? staffRepository = null,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _staffReader = staffReader;
        _l = localizer;
        _currentUser = currentUser;
        _staffRepository = staffRepository;
        _scopeResolver = scopeResolver;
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

        var tenantError = HrmsBranchScopeHelper.VerifyTenantOwnership(
            _currentUser,
            entity.TenantId
        );
        if (tenantError is not null)
        {
            return tenantError;
        }

        var existingAccess = await HrmsBranchScopeHelper.EnsureCanAccessEncryptedStaffAsync(
            entity.StaffMemberId,
            _idEncryption,
            _staffRepository,
            _scopeResolver,
            _currentUser,
            _l,
            ct,
            "Operational branch scope denies modifying this staff availability."
        );
        if (existingAccess.IsFailure)
        {
            return existingAccess.Error;
        }

        var targetAccess = await HrmsBranchScopeHelper.EnsureCanAccessEncryptedStaffAsync(
            request.StaffMemberId,
            _idEncryption,
            _staffRepository,
            _scopeResolver,
            _currentUser,
            _l,
            ct,
            "Operational branch scope denies reassigning this staff availability."
        );
        if (targetAccess.IsFailure)
        {
            return targetAccess.Error;
        }

        var tenantId = entity.TenantId
            ?? HrmsBranchScopeHelper.ResolveEffectiveTenantId(_currentUser, null);
        if (tenantId.HasValue)
        {
            var staffResult = await _staffReader.GetByIdAsync(
                tenantId.Value,
                targetAccess.Value.Id,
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
