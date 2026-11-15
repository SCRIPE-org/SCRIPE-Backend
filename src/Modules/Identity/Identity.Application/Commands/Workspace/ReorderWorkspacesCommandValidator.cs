using FluentValidation;

namespace Identity.Application.Commands.Workspace;

/// <summary>
/// Validator for ReorderWorkspacesCommand.
/// </summary>
public sealed class ReorderWorkspacesCommandValidator : AbstractValidator<ReorderWorkspacesCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ReorderWorkspacesCommandValidator"/> class.
    /// </summary>
    public ReorderWorkspacesCommandValidator()
    {
        RuleFor(v => v.Items).NotEmpty();
    }
}
