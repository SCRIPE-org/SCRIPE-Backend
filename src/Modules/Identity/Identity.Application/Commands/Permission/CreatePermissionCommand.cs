using Core.Application.Common;
using Core.Application.Messaging;
using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Identity.Application.DTOs.Permission;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using FluentValidation;

namespace Identity.Application.Commands.Permission;

/// <summary>
/// Create permission command - Allows admins to create new dynamic permissions
/// </summary>
public sealed record CreatePermissionCommand(
    string Resource,
    string Action,
    string? Description,
    string? Category,
    string DefaultScope = "own_site",
    int DisplayOrder = 0
) : ICommand<string>;

/// <summary>
/// Handler for create permission command
/// </summary>
public sealed class CreatePermissionCommandHandler : ICommandHandler<CreatePermissionCommand, string>
{
    private readonly IPermissionRepository _permissionRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;

    public CreatePermissionCommandHandler(
        IPermissionRepository permissionRepository,
        IIdEncryptionService idEncryption,
        IUnitOfWork unitOfWork)
    {
        _permissionRepository = permissionRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<string>> Handle(CreatePermissionCommand request, CancellationToken ct)
    {
        var resource = request.Resource.ToLowerInvariant();
        var action = request.Action.ToLowerInvariant();

        // Check if already exists
        var existing = await _permissionRepository.GetByCodeAsync(resource, action, ct);
        if (existing != null)
        {
            return Error.Conflict($"Permission '{resource}.{action}' already exists");
        }

        var permission = new Identity.Domain.Entities.Permission
        {
            Id = Guid.NewGuid(),
            Resource = resource,
            Action = action,
            Description = request.Description,
            Category = request.Category,
            DefaultScope = request.DefaultScope,
            DisplayOrder = request.DisplayOrder,
            IsActive = true,
            IsSystem = false
        };

        await _permissionRepository.AddAsync(permission, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(permission.Id);
    }
}

/// <summary>
/// Validator for create permission command
/// </summary>
public sealed class CreatePermissionCommandValidator : AbstractValidator<CreatePermissionCommand>
{
    public CreatePermissionCommandValidator()
    {
        RuleFor(x => x.Resource)
            .NotEmpty().WithMessage("Resource is required")
            .MaximumLength(100)
            .Matches("^[a-z_]+$").WithMessage("Resource must be lowercase letters and underscores only");

        RuleFor(x => x.Action)
            .NotEmpty().WithMessage("Action is required")
            .MaximumLength(50)
            .Matches("^[a-z_]+$").WithMessage("Action must be lowercase letters and underscores only");

        RuleFor(x => x.DefaultScope)
            .Must(scope => new[] { "all", "own_site", "own_site_children", "own" }.Contains(scope))
            .WithMessage("Scope must be: all, own_site, own_site_children, or own");
    }
}
