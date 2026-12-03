using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Hrms.Application.Abstractions;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

public sealed class TransferEmployeeCommandHandler
    : IRequestHandler<TransferEmployeeCommand, Result>
{
    private readonly IStaffMemberRepository _repository;
    private readonly IEmploymentLifecycleChangeRepository _lifecycleRepository;
    private readonly IBranchReader _branchReader;
    private readonly IDepartmentReader _departmentReader;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public TransferEmployeeCommandHandler(
        IStaffMemberRepository repository,
        IEmploymentLifecycleChangeRepository lifecycleRepository,
        IBranchReader branchReader,
        IDepartmentReader departmentReader,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser
    )
    {
        _repository = repository;
        _lifecycleRepository = lifecycleRepository;
        _branchReader = branchReader;
        _departmentReader = departmentReader;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(TransferEmployeeCommand request, CancellationToken ct)
    {
        var staffId = _idEncryption.TryDecrypt(request.StaffMemberId);
        if (staffId is null || staffId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("staffMember") }]
            );
        }

        var entity = await _repository.GetByIdAsync(staffId.Value, ct);
        if (entity is null || entity.IsDeleted)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["entity.notFound", new { entity = _l.Entity("staffMember") }]
            );
        }

        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }
        if (entity.TenantId.HasValue && entity.TenantId.Value != tenantId.Value)
        {
            return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Cross-tenant access forbidden.");
        }

        // Decrypt and validate branch
        var newBranchGuid = _idEncryption.TryDecrypt(request.NewHomeBranchId);
        if (newBranchGuid is null || newBranchGuid == Guid.Empty)
        {
            return Error.Validation(ErrorCodes.ValidationFailed, "Valid home branch is required.");
        }

        var branchResult = await _branchReader.GetByIdAsync(
            tenantId.Value,
            newBranchGuid.Value,
            ct
        );
        if (branchResult.IsFailure || !branchResult.Value.IsActive)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Specified branch not found in tenant or is inactive."
            );
        }
        var newBranchName = branchResult.Value.Name;

        // Decrypt and validate primary department (must belong to new branch)
        Guid? newPrimaryDeptGuid = null;
        string? newPrimaryDeptName = null;
        if (!string.IsNullOrWhiteSpace(request.NewPrimaryDepartmentId))
        {
            var decDept = _idEncryption.TryDecrypt(request.NewPrimaryDepartmentId);
            if (decDept is null || decDept == Guid.Empty)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Invalid primary department ID."
                );
            }

            var deptResult = await _departmentReader.GetByIdAsync(
                tenantId.Value,
                decDept.Value,
                ct
            );
            if (deptResult.IsFailure || !deptResult.Value.IsActive)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Primary department not found in tenant or is inactive."
                );
            }
            if (deptResult.Value.BranchId != newBranchGuid.Value)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Primary department must belong to the specified home branch."
                );
            }

            newPrimaryDeptGuid = decDept.Value;
            newPrimaryDeptName = !string.IsNullOrWhiteSpace(deptResult.Value.NameEn)
                ? deptResult.Value.NameEn
                : deptResult.Value.Name;
        }

        // Decrypt and validate additional departments
        var newAdditionalDeptGuids = new List<Guid>();
        if (
            request.NewAdditionalDepartmentIds != null
            && request.NewAdditionalDepartmentIds.Count > 0
        )
        {
            foreach (var encDeptId in request.NewAdditionalDepartmentIds)
            {
                if (string.IsNullOrWhiteSpace(encDeptId))
                    continue;
                var dec = _idEncryption.TryDecrypt(encDeptId);
                if (dec is null || dec == Guid.Empty)
                {
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        $"Invalid department ID: '{encDeptId}'."
                    );
                }

                if (dec.Value == newPrimaryDeptGuid)
                    continue; // duplicate of primary

                var deptResult = await _departmentReader.GetByIdAsync(
                    tenantId.Value,
                    dec.Value,
                    ct
                );
                if (deptResult.IsFailure || !deptResult.Value.IsActive)
                {
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        $"Additional department not found in tenant or is inactive."
                    );
                }
                if (deptResult.Value.BranchId != newBranchGuid.Value)
                {
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        $"Additional department must belong to the specified home branch."
                    );
                }

                if (!newAdditionalDeptGuids.Contains(dec.Value))
                {
                    newAdditionalDeptGuids.Add(dec.Value);
                }
            }
        }

        var prevBranch = entity.HomeBranchId;
        var prevPrimaryDept = entity.PrimaryDepartmentId;

        var prevBranchName = "None";
        if (prevBranch.HasValue)
        {
            var prevBranchRes = await _branchReader.GetByIdAsync(
                tenantId.Value,
                prevBranch.Value,
                ct
            );
            if (prevBranchRes.IsSuccess && !string.IsNullOrWhiteSpace(prevBranchRes.Value.Name))
            {
                prevBranchName = prevBranchRes.Value.Name;
            }
        }

        var prevDeptName = "None";
        if (prevPrimaryDept.HasValue)
        {
            var prevDeptRes = await _departmentReader.GetByIdAsync(
                tenantId.Value,
                prevPrimaryDept.Value,
                ct
            );
            if (prevDeptRes.IsSuccess)
            {
                var resolved = !string.IsNullOrWhiteSpace(prevDeptRes.Value.NameEn)
                    ? prevDeptRes.Value.NameEn
                    : prevDeptRes.Value.Name;
                if (!string.IsNullOrWhiteSpace(resolved))
                {
                    prevDeptName = resolved;
                }
            }
        }

        // Apply changes
        entity.HomeBranchId = newBranchGuid.Value;
        entity.PrimaryDepartmentId = newPrimaryDeptGuid;
        entity.AdditionalDepartmentIds = newAdditionalDeptGuids;

        // Record lifecycle change
        var change = new EmploymentLifecycleChange
        {
            TenantId = entity.TenantId,
            StaffMemberId = entity.Id,
            ChangeType = "Transfer",
            EffectiveDate = request.EffectiveDate.Date,
            Reason = request.Reason,
            Notes = request.Notes,
            PreviousHomeBranchId = prevBranch,
            NewHomeBranchId = newBranchGuid.Value,
            PreviousPrimaryDepartmentId = prevPrimaryDept,
            NewPrimaryDepartmentId = newPrimaryDeptGuid,
            PreviousSummary = $"Branch: {prevBranchName}, Dept: {prevDeptName}",
            NewSummary = $"Branch: {newBranchName}, Dept: {newPrimaryDeptName ?? "None"}",
        };

        await _lifecycleRepository.AddAsync(change, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
