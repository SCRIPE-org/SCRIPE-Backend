using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Hrms.Application.Abstractions;
using Hrms.Application.Services;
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
    private readonly IStaffMemberRepository? _staffRepository;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public CreateStaffAvailabilityCommandHandler(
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

    public async Task<Result<string>> Handle(
        CreateStaffAvailabilityCommand request,
        CancellationToken ct
    )
    {
        var tenantResult = HrmsBranchScopeHelper.RequireTenantContext(_currentUser);
        if (tenantResult.IsFailure)
        {
            return tenantResult.Error;
        }
        var tenantId = tenantResult.Value;

        var staffAccess = await HrmsBranchScopeHelper.EnsureCanAccessEncryptedStaffAsync(
            request.StaffMemberId,
            _idEncryption,
            _staffRepository,
            _scopeResolver,
            _currentUser,
            _l,
            ct,
            "Operational branch scope denies adding availability for this staff member."
        );
        if (staffAccess.IsFailure)
        {
            return staffAccess.Error;
        }

        var staffResult = await _staffReader.GetByIdAsync(tenantId, staffAccess.Value.Id, ct);
        if (staffResult.IsFailure)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("staffMember"));
        }

        var entity = new StaffAvailability
        {
            TenantId = tenantId,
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
