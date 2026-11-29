using FluentValidation;

namespace Identity.Application.Commands.Account;

/// <summary>
/// FluentValidation rules for <see cref="ResetAdminWorkspaceEntryCommand"/>.
/// </summary>
public sealed class ResetAdminWorkspaceEntryCommandValidator
    : AbstractValidator<ResetAdminWorkspaceEntryCommand>
{
    /// <summary>
    /// Initializes validation rules for <see cref="ResetAdminWorkspaceEntryCommand"/>.
    /// </summary>
    public ResetAdminWorkspaceEntryCommandValidator()
    {
        RuleFor(x => x.WorkspaceKey).NotEmpty().MaximumLength(50);
    }
}
