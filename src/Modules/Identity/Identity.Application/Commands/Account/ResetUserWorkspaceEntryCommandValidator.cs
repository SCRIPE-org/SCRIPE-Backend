using FluentValidation;

namespace Identity.Application.Commands.Account;

/// <summary>
/// FluentValidation rules for <see cref="ResetUserWorkspaceEntryCommand"/>.
/// </summary>
public sealed class ResetUserWorkspaceEntryCommandValidator
    : AbstractValidator<ResetUserWorkspaceEntryCommand>
{
    /// <summary>
    /// Initializes validation rules for <see cref="ResetUserWorkspaceEntryCommand"/>.
    /// </summary>
    public ResetUserWorkspaceEntryCommandValidator()
    {
        RuleFor(x => x.WorkspaceKey).NotEmpty().MaximumLength(50);
    }
}
