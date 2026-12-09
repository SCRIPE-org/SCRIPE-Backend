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
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public CreateDepartmentCommandHandler(
        IDepartmentRepository repository,
        IBranchRepository branchRepository,
        IIdEncryptionService idEncryption,
        IOrganizationCoreUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _repository = repository;
        _branchRepository = branchRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
        _scopeResolver = scopeResolver;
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

        if (branch.TenantId != tenantId.Value)
        {
            return Error.Forbidden(
                ErrorCodes.TenantAccessDenied,
                _l["entity.accessDenied", new { entity = _l.Entity("branch") }]
            );
        }

        if (
            !await OrganizationBranchScopeHelper.CanAccessBranchAsync(
                _scopeResolver,
                _currentUser,
                branch.Id,
                ct,
                tenantId.Value
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                _l["entity.accessDenied", new { entity = _l.Entity("department") }]
            );
        }

        if (!branch.IsActive)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Cannot assign a department to an inactive branch."
            );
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

            if (parent.TenantId != tenantId.Value)
            {
                return Error.Forbidden(
                    ErrorCodes.TenantAccessDenied,
                    _l["entity.accessDenied", new { entity = _l.Entity("department") }]
                );
            }

            if (parent.BranchId != branchId.Value)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Parent department must belong to the same branch."
                );
            }

            if (!parent.IsActive)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Parent department must be active."
                );
            }
        }

        var nameEn = !string.IsNullOrWhiteSpace(request.NameEn)
            ? request.NameEn.Trim()
            : (request.Name ?? string.Empty).Trim();
        var nameAr = !string.IsNullOrWhiteSpace(request.NameAr) ? request.NameAr.Trim() : nameEn;
        var displayName = !string.IsNullOrWhiteSpace(request.Name) ? request.Name.Trim() : nameEn;

        var entityId = Guid.NewGuid();
        var normalizedCode = !string.IsNullOrWhiteSpace(request.Code)
            ? request.Code.Trim().ToUpperInvariant()
            : $"DEPT-{entityId.ToString("N")[..8].ToUpperInvariant()}";

        if (await _repository.ExistsByCodeAsync(tenantId.Value, normalizedCode, null, ct))
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                $"A department with code '{normalizedCode}' already exists."
            );
        }

        if (
            await _repository.ExistsByNameInBranchAsync(
                tenantId.Value,
                branchId.Value,
                nameEn,
                nameAr,
                null,
                ct
            )
        )
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                "A department with the same name already exists in this branch."
            );
        }

        var entity = new Department
        {
            Id = entityId,
            TenantId = tenantId.Value,
            Code = normalizedCode,
            Name = displayName,
            NameEn = nameEn,
            NameAr = nameAr,
            Description = string.IsNullOrWhiteSpace(request.Description)
                ? null
                : request.Description.Trim(),
            BranchId = branchId.Value,
            ParentDepartmentId = parentDepartmentId,
            IsActive = request.IsActive,
        };

        await _repository.AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(entity.Id);
    }
}
