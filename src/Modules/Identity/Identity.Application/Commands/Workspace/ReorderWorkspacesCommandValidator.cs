using FluentValidation;

namespace Identity.Application.Commands.Workspace;

/// <summary>
/// Validator for ReorderWorkspacesCommand.
/// </summary>
public sealed class ReorderWorkspacesCommandValidator : AbstractValidator<ReorderWorkspacesCommand>
{
    public ReorderWorkspacesCommandValidator()
    {
            RuleFor(v => v.Items).NotEmpty();
    }
}
