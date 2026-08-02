using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using OrganizationCore.Application.Abstractions;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Handler for CreateDepartmentCommand
/// </summary>
public sealed class CreateDepartmentCommandHandler : IRequestHandler<CreateDepartmentCommand, Result<string>>
{
    private readonly IDepartmentRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOrganizationCoreUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;

    public CreateDepartmentCommandHandler(
        IDepartmentRepository repository,
        IIdEncryptionService idEncryption,
        IOrganizationCoreUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
    }

    public async Task<Result<string>> Handle(CreateDepartmentCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId ?? Guid.Empty;
        var maxDepts = await _featureChecker.GetLimitAsync(tenantId, "OrganizationCore.Departments.MaxPerTenant", ct);
        if (maxDepts >= 0)
        {
            var currentCount = await _repository.CountAsync(x => x.TenantId == tenantId && !x.IsDeleted, ct);
            if (currentCount >= maxDepts)
            {
                return Error.Validation(ErrorCodes.ValidationFailed, $"Maximum departments limit reached ({maxDepts}).");
            }
        }
        var entity = new Department
        {
            TenantId = _currentUser.TenantId,
            Name = request.Name,
            BranchId = request.BranchId,
            ParentDepartmentId = request.ParentDepartmentId,
        };

        await _repository.AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(entity.Id);
    }
}