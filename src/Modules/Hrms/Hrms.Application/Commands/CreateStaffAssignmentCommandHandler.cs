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
    private readonly IStaffMemberRepository? _staffRepository;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;
    private readonly IOperationalScopeCacheStampService? _scopeCacheStamp;

    public CreateStaffAssignmentCommandHandler(
        IStaffAssignmentRepository repository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        IStaffReader staffReader,
        IEntityTypeRegistry entityTypes,
        IEntityExistenceRegistry entityExistence,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IStaffMemberRepository? staffRepository = null,
        IOperationalScopeAccessResolver? scopeResolver = null,
        IOperationalScopeCacheStampService? scopeCacheStamp = null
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
        _staffRepository = staffRepository;
        _scopeResolver = scopeResolver;
        _scopeCacheStamp = scopeCacheStamp;
    }

    public async Task<Result<string>> Handle(
        CreateStaffAssignmentCommand request,
        CancellationToken ct
    )
    {
        var tenantResult = HrmsBranchScopeHelper.RequireTenantContext(_currentUser);
        if (tenantResult.IsFailure)
        {
            return tenantResult.Error;
        }
        var tenantId = tenantResult.Value;

        var staffResult = await HrmsBranchScopeHelper.EnsureCanAccessEncryptedStaffAsync(
            request.StaffMemberId,
            _idEncryption,
            _staffRepository,
            _scopeResolver,
            _currentUser,
            _l,
            ct,
            "Operational branch scope denies assigning organizational units to this staff member."
        );
        if (staffResult.IsFailure)
        {
            return staffResult.Error;
        }
        var staff = staffResult.Value;

        var readerCheck = await _staffReader.GetByIdAsync(tenantId, staff.Id, ct);
        if (readerCheck.IsFailure)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("staffMember"));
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

        var exists = await OrganizationUnitValidator.ExistsAsync(
            organizationUnitId.Value,
            _entityTypes,
            _entityExistence,
            tenantId,
            ct
        );
        if (!exists)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("organizationUnit"));
        }

        var entity = new StaffAssignment
        {
            TenantId = tenantId,
            StaffMemberId = request.StaffMemberId,
            OrganizationUnitId = request.OrganizationUnitId,
            AssignmentType = request.AssignmentType,
            ValidFrom = request.ValidFrom,
            ValidTo = request.ValidTo,
        };

        await _repository.AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);
        await HrmsBranchScopeHelper.BumpStaffScopeStampAsync(_scopeCacheStamp, staff, ct);

        return _idEncryption.Encrypt(entity.Id);
    }
}
