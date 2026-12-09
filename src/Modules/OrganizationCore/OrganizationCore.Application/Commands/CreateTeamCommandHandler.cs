using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using OrganizationCore.Application.Abstractions;
using OrganizationCore.Application.Services;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Handler for CreateTeamCommand
/// </summary>
public sealed class CreateTeamCommandHandler : IRequestHandler<CreateTeamCommand, Result<string>>
{
    private readonly ITeamRepository _repository;
    private readonly IDepartmentRepository _departmentRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOrganizationCoreUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public CreateTeamCommandHandler(
        ITeamRepository repository,
        IDepartmentRepository departmentRepository,
        IIdEncryptionService idEncryption,
        IOrganizationCoreUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _repository = repository;
        _departmentRepository = departmentRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<string>> Handle(CreateTeamCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var departmentId = _idEncryption.TryDecrypt(request.DepartmentId);
        if (departmentId is null || departmentId == Guid.Empty)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["entity.invalidId", new { entity = _l.Entity("department") }]
            );
        }

        var maxTeams = await _featureChecker.GetLimitAsync(
            tenantId.Value,
            "OrganizationCore.Teams.MaxPerTenant",
            ct
        );
        if (maxTeams >= 0)
        {
            var currentCount = await _repository.CountAsync(
                x => x.TenantId == tenantId && !x.IsDeleted,
                ct
            );
            if (currentCount >= maxTeams)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    $"Maximum teams limit reached ({maxTeams})."
                );
            }
        }

        var department = await _departmentRepository.GetByIdAsync(departmentId.Value, ct);
        if (department == null || department.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("department"));
        }

        if (department.TenantId != tenantId.Value)
        {
            return Error.Forbidden(
                ErrorCodes.TenantAccessDenied,
                _l["entity.accessDenied", new { entity = _l.Entity("department") }]
            );
        }

        if (
            !await OrganizationBranchScopeHelper.CanAccessBranchAsync(
                _scopeResolver,
                _currentUser,
                department.BranchId,
                ct,
                tenantId.Value
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                _l["entity.accessDenied", new { entity = _l.Entity("team") }]
            );
        }

        var entity = new Team
        {
            TenantId = tenantId.Value,
            Name = request.Name,
            DepartmentId = departmentId.Value,
        };

        await _repository.AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(entity.Id);
    }
}
