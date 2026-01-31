using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Handler for CreateTenantCommand
/// </summary>
public sealed class CreateTenantCommandHandler : ICommandHandler<CreateTenantCommand, string>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;

    public CreateTenantCommandHandler(
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        IUnitOfWork unitOfWork,
        IDataScopeService dataScopeService
    )
    {
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
    }

    public async Task<Result<string>> Handle(CreateTenantCommand request, CancellationToken ct)
    {
        // Check code uniqueness
        if (await _tenantRepository.CodeExistsAsync(request.Code, null, ct))
        {
            return Error.Conflict($"Tenant with code '{request.Code}' already exists");
        }

        var tenant = new Identity.Domain.Entities.Tenant
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            Code = request.Code,
            Description = request.Description,
            Address = request.Address,
            IsActive = true,
            HierarchyLevel = 0,
            HierarchyPath = "/",
        };

        // Handle parent tenant
        if (!string.IsNullOrEmpty(request.ParentTenantId))
        {
            var parentId = _idEncryption.Decrypt(request.ParentTenantId);
            var parent = await _tenantRepository.GetByIdAsync(parentId, ct);
            if (parent == null)
            {
                return Error.NotFound("Parent tenant not found");
            }

            // Validate Data Scope for Parent Tenant
            var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("tenants.create", ct);
            if (accessibleTenantIds != null)
            {
                if (!accessibleTenantIds.Contains(parent.Id))
                {
                    return Error.NotFound("Parent tenant not found");
                }
            }

            tenant.ParentTenantId = parentId;
            tenant.HierarchyLevel = parent.HierarchyLevel + 1;
            tenant.HierarchyPath = $"{parent.HierarchyPath}{parent.Id}/";
        }

        await _tenantRepository.AddAsync(tenant, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(tenant.Id);
    }
}

/// <summary>
/// Handler for UpdateTenantCommand
/// </summary>
public sealed class UpdateTenantCommandHandler : ICommandHandler<UpdateTenantCommand>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;

    public UpdateTenantCommandHandler(
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        IUnitOfWork unitOfWork,
        IDataScopeService dataScopeService
    )
    {
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
    }

    public async Task<Result> Handle(UpdateTenantCommand request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
        {
            return Error.NotFound("Invalid tenant ID");
        }

        var tenant = await _tenantRepository.GetByIdAsync(id, ct);
        if (tenant == null || tenant.IsDeleted)
        {
            return Error.NotFound("Tenant not found");
        }

        // Validate Data Scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("tenants.update", ct);
        if (accessibleTenantIds != null)
        {
            if (!accessibleTenantIds.Contains(tenant.Id))
            {
                return Error.NotFound("Tenant not found");
            }
        }

        tenant.Name = request.Name;
        tenant.Description = request.Description;
        tenant.Address = request.Address;
        tenant.IsActive = request.IsActive;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}

/// <summary>
/// Handler for DeleteTenantCommand
/// </summary>
public sealed class DeleteTenantCommandHandler : ICommandHandler<DeleteTenantCommand>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;

    public DeleteTenantCommandHandler(
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        IUnitOfWork unitOfWork,
        IDataScopeService dataScopeService
    )
    {
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
    }

    public async Task<Result> Handle(DeleteTenantCommand request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
        {
            return Error.NotFound("Invalid tenant ID");
        }

        var tenant = await _tenantRepository.GetByIdAsync(id, ["ChildTenants"], ct);
        if (tenant == null || tenant.IsDeleted)
        {
            return Error.NotFound("Tenant not found");
        }

        // Validate Data Scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("tenants.delete", ct);
        if (accessibleTenantIds != null)
        {
            if (!accessibleTenantIds.Contains(tenant.Id))
            {
                return Error.NotFound("Tenant not found");
            }
        }

        // Check if tenant has children
        if (tenant.ChildTenants?.Count > 0)
        {
            return Error.Validation(
                "Cannot delete tenant with child tenants. Delete children first."
            );
        }

        _tenantRepository.Delete(tenant);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
