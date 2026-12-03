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
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IStaffMemberCreationService _creationService;

    public CreateStaffMemberCommandHandler(
        IStaffMemberRepository repository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        IAdminReader adminReader,
        IUserReader userReader,
        IBranchReader branchReader,
        IDepartmentReader departmentReader,
        IJobDefinitionRepository jobDefinitionRepository,
        IJobGradeRepository jobGradeRepository,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker,
        IEmploymentLifecycleChangeRepository? lifecycleRepository = null,
        IStaffMemberCreationService? creationService = null,
        ISequenceGenerator? sequenceGenerator = null
    )
    {
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _creationService =
            creationService
            ?? new StaffMemberCreationService(
                repository,
                idEncryption,
                adminReader,
                userReader,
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
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var createResult = await _creationService.CreateAsync(
            new StaffMemberCreationInput(
                TenantId: tenantId.Value,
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
                FullName: request.FullName
            ),
            ct
        );

        if (createResult.IsFailure)
        {
            return createResult.Error;
        }

        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(createResult.Value.StaffMember.Id);
    }
}
