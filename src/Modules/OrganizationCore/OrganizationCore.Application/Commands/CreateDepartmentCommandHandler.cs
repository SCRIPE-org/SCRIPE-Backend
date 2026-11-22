using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using OrganizationCore.Application.Abstractions;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Handler for CreateDepartmentCommand
/// </summary>
public sealed class CreateDepartmentCommandHandler
    : IRequestHandler<CreateDepartmentCommand, Result<string>>
{
    private readonly IDepartmentRepository _repository;
    private readonly IBranchRepository _branchRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOrganizationCoreUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;

    public CreateDepartmentCommandHandler(
        IDepartmentRepository repository,
        IBranchRepository branchRepository,
        IIdEncryptionService idEncryption,
        IOrganizationCoreUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker
    )
    {
        _repository = repository;
        _branchRepository = branchRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
    }

    public async Task<Result<string>> Handle(CreateDepartmentCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var branchId = _idEncryption.TryDecrypt(request.BranchId);
        if (branchId is null || branchId == Guid.Empty)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["entity.invalidId", new { entity = _l.Entity("branch") }]
            );
        }

        var maxDepts = await _featureChecker.GetLimitAsync(
            tenantId.Value,
            "OrganizationCore.Departments.MaxPerTenant",
            ct
        );
        if (maxDepts >= 0)
        {
            var currentCount = await _repository.CountAsync(
                x => x.TenantId == tenantId && !x.IsDeleted,
                ct
            );
            if (currentCount >= maxDepts)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    $"Maximum departments limit reached ({maxDepts})."
                );
            }
        }

        var branch = await _branchRepository.GetByIdAsync(branchId.Value, ct);
        if (branch == null || branch.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("branch"));
        }

        // A brand-new department can never be its own ancestor -- nothing can reference an id
        // that doesn't exist yet -- so the composition-cycle guard only applies on reparenting an
        // EXISTING department (see UpdateDepartmentCommandHandler).
        Guid? parentDepartmentId = null;
        if (!string.IsNullOrWhiteSpace(request.ParentDepartmentId))
        {
            parentDepartmentId = _idEncryption.TryDecrypt(request.ParentDepartmentId);
            if (parentDepartmentId is null || parentDepartmentId == Guid.Empty)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    _l["entity.invalidId", new { entity = _l.Entity("department") }]
                );
            }

            var parent = await _repository.GetByIdAsync(parentDepartmentId.Value, ct);
            if (parent == null || parent.IsDeleted)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("department"));
            }
        }

        var entity = new Department
        {
            TenantId = tenantId.Value,
            Name = request.Name,
            BranchId = branchId.Value,
            ParentDepartmentId = parentDepartmentId,
        };

        await _repository.AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(entity.Id);
    }
}
