using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.Services;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

/// <summary>
/// Handler for CreateStaffMemberCommand.
/// Delegates staff validation, code generation, and Hire lifecycle recording to <see cref="IStaffMemberCreationService"/>.
/// </summary>
public sealed class CreateStaffMemberCommandHandler
    : IRequestHandler<CreateStaffMemberCommand, Result<string>>
{
    private readonly IDistributedLock? _linkLocks;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IStaffMemberCreationService _creationService;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;
    private readonly IOperationalScopeCacheStampService? _scopeCacheStamp;

    public CreateStaffMemberCommandHandler(
        IStaffMemberRepository repository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        IUserReader userReader,
        ICustomerAccountReader customerAccountReader,
        IBranchReader branchReader,
        IDepartmentReader departmentReader,
        IJobDefinitionRepository jobDefinitionRepository,
        IJobGradeRepository jobGradeRepository,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker,
        IEmploymentLifecycleChangeRepository? lifecycleRepository = null,
        IStaffMemberCreationService? creationService = null,
        ISequenceGenerator? sequenceGenerator = null,
        IOperationalScopeAccessResolver? scopeResolver = null,
        IOperationalScopeCacheStampService? scopeCacheStamp = null,
        IDistributedLock? linkLocks = null
    )
    {
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _linkLocks = linkLocks;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
        _scopeCacheStamp = scopeCacheStamp;
        _creationService =
            creationService
            ?? new StaffMemberCreationService(
                repository,
                idEncryption,
                userReader,
                customerAccountReader,
                branchReader,
                departmentReader,
                jobDefinitionRepository,
                jobGradeRepository,
                localizer,
                featureChecker,
                lifecycleRepository,
                sequenceGenerator
            );
    }

    public async Task<Result<string>> Handle(CreateStaffMemberCommand request, CancellationToken ct)
    {
        var tenantResult = HrmsBranchScopeHelper.RequireTenantContext(_currentUser);
        if (tenantResult.IsFailure)
        {
            return tenantResult.Error;
        }
        var tenantId = tenantResult.Value;

        if (!string.IsNullOrWhiteSpace(request.HomeBranchId))
        {
            var decBranch = _idEncryption.TryDecrypt(request.HomeBranchId);
            if (
                decBranch is { } branchGuid
                && branchGuid != Guid.Empty
                && !await HrmsBranchScopeHelper.CanAccessExplicitBranchAsync(
                    _scopeResolver,
                    _currentUser,
                    branchGuid,
                    ct,
                    tenantId
                )
            )
            {
                return Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "Operational branch scope denies creating staff in this branch."
                );
            }
        }
        else if (
            !await HrmsBranchScopeHelper.HasTenantWideScopeAsync(
                _scopeResolver,
                _currentUser,
                ct,
                tenantId
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Tenant-wide operational scope is required to create staff without a home branch."
            );
        }

        await using var lease = new StaffIdentityLinkLease(_linkLocks, _unitOfWork);
        if (
            !string.IsNullOrEmpty(request.IdentityUserId)
            && !await lease.TryAcquireAsync(
                tenantId,
                null,
                _idEncryption.TryDecrypt(request.IdentityUserId),
                ct
            )
        )
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "The staff account link is being updated. Retry the request."
            );

        var createResult = await _creationService.CreateAsync(
            new StaffMemberCreationInput(
                TenantId: tenantId,
                IdentityUserId: request.IdentityUserId,
                FirstName: request.FirstName,
                LastName: request.LastName,
                Email: request.Email,
                Phone: request.Phone,
                JobTitle: request.JobTitle,
                EmployeeCode: request.EmployeeCode,
                HireDate: request.HireDate,
                HomeBranchId: request.HomeBranchId,
                PrimaryDepartmentId: request.PrimaryDepartmentId,
                AdditionalDepartmentIds: request.AdditionalDepartmentIds,
                JobDefinitionId: request.JobDefinitionId,
                JobGradeId: request.JobGradeId,
                DirectManagerId: request.DirectManagerId,
                IsActive: request.IsActive,
                ProbationStartDate: request.ProbationStartDate,
                ProbationEndDate: request.ProbationEndDate,
                FullName: request.FullName,
                WorkerCategory: request.WorkerCategory,
                TradeSpecialty: request.TradeSpecialty,
                SubcontractorName: request.SubcontractorName,
                SubcontractReference: request.SubcontractReference,
                IsSubjectToSocialInsurance: request.IsSubjectToSocialInsurance
            ),
            ct
        );

        if (createResult.IsFailure)
        {
            return createResult.Error;
        }

        await _unitOfWork.SaveChangesAsync(ct);
        await HrmsBranchScopeHelper.BumpStaffScopeStampAsync(
            _scopeCacheStamp,
            createResult.Value.StaffMember,
            ct
        );

        return _idEncryption.Encrypt(createResult.Value.StaffMember.Id);
    }
}
