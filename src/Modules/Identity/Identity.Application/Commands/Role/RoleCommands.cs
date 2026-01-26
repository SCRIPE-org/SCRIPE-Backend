using Core.Application.Common;
using Core.Application.Messaging;
using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Identity.Application.DTOs.Role;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using FluentValidation;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Create role command
/// </summary>
public sealed record CreateRoleCommand(
    string Name,
    string Code,
    string? Description,
    string? SiteId,  // Encrypted
    int Priority = 0
) : ICommand<string>;

/// <summary>
/// Handler for create role command
/// </summary>
public sealed class CreateRoleCommandHandler : ICommandHandler<CreateRoleCommand, string>
{
    private readonly IRoleRepository _roleRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;

    public CreateRoleCommandHandler(
        IRoleRepository roleRepository,
        IIdEncryptionService idEncryption,
        IUnitOfWork unitOfWork)
    {
        _roleRepository = roleRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<string>> Handle(CreateRoleCommand request, CancellationToken ct)
    {
        var code = request.Code.ToUpperInvariant();

        // Check if code already exists
        if (await _roleRepository.CodeExistsAsync(code, null, ct))
        {
            return Error.Conflict($"Role with code '{code}' already exists");
        }

        // Decrypt site ID if provided
        Guid? siteId = null;
        if (!string.IsNullOrEmpty(request.SiteId))
        {
            siteId = _idEncryption.TryDecrypt(request.SiteId);
            if (!siteId.HasValue)
            {
                return Error.Validation("Invalid site ID");
            }
        }

        var role = new Identity.Domain.Entities.Role
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            Code = code,
            Description = request.Description,
            SiteId = siteId,
            Priority = request.Priority,
            IsActive = true,
            IsSystem = false,
            CreatedAt = DateTime.UtcNow
        };

        await _roleRepository.AddAsync(role, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(role.Id);
    }
}

/// <summary>
/// Assign permissions to a role
/// </summary>
public sealed record AssignPermissionsToRoleCommand(
    string RoleId,  // Encrypted
    IReadOnlyList<PermissionAssignment> Permissions
) : ICommand<bool>;

/// <summary>
/// Handler for assign permissions command
/// </summary>
public sealed class AssignPermissionsToRoleCommandHandler : ICommandHandler<AssignPermissionsToRoleCommand, bool>
{
    private readonly IRoleRepository _roleRepository;
    private readonly IPermissionRepository _permissionRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;

    public AssignPermissionsToRoleCommandHandler(
        IRoleRepository roleRepository,
        IPermissionRepository permissionRepository,
        IIdEncryptionService idEncryption,
        IUnitOfWork unitOfWork)
    {
        _roleRepository = roleRepository;
        _permissionRepository = permissionRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<bool>> Handle(AssignPermissionsToRoleCommand request, CancellationToken ct)
    {
        var roleId = _idEncryption.TryDecrypt(request.RoleId);
        if (!roleId.HasValue)
        {
            return Error.NotFound("Role not found");
        }

        var role = await _roleRepository.GetWithPermissionsAsync(roleId.Value, ct);
        if (role == null)
        {
            return Error.NotFound("Role not found");
        }

        // Clear existing permissions
        role.RolePermissions.Clear();

        // Add new permissions
        foreach (var assignment in request.Permissions)
        {
            var permissionId = _idEncryption.TryDecrypt(assignment.PermissionId);
            if (!permissionId.HasValue) continue;

            var permission = await _permissionRepository.GetByIdAsync(permissionId.Value, ct);
            if (permission == null) continue;

            var rolePermission = new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = role.Id,
                PermissionId = permissionId.Value,
                ScopeOverride = assignment.ScopeOverride,
                RestrictedFieldsJson = assignment.RestrictedFields != null 
                    ? System.Text.Json.JsonSerializer.Serialize(assignment.RestrictedFields)
                    : null,
                IsActive = true
            };

            role.RolePermissions.Add(rolePermission);
        }

        await _unitOfWork.SaveChangesAsync(ct);

        return true;
    }
}

/// <summary>
/// Validator for create role command
/// </summary>
public sealed class CreateRoleCommandValidator : AbstractValidator<CreateRoleCommand>
{
    public CreateRoleCommandValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Name is required")
            .MaximumLength(100);

        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("Code is required")
            .MaximumLength(50)
            .Matches("^[A-Za-z_]+$").WithMessage("Code must be letters and underscores only");
    }
}
