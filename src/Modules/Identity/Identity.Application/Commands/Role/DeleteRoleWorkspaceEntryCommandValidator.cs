using FluentValidation;

namespace Identity.Application.Commands.Role;

/// <summary>
/// FluentValidation rules for <see cref="DeleteRoleWorkspaceEntryCommand"/>.
/// </summary>
public sealed class DeleteRoleWorkspaceEntryCommandValidator
    : AbstractValidator<DeleteRoleWorkspaceEntryCommand>
{
    /// <summary>
    /// Initializes validation rules for <see cref="DeleteRoleWorkspaceEntryCommand"/>.
    /// </summary>
    public DeleteRoleWorkspaceEntryCommandValidator()
    {
        RuleFor(x => x.RoleId).NotEmpty();
        RuleFor(x => x.WorkspaceKey).NotEmpty().MaximumLength(50);
    }
}
