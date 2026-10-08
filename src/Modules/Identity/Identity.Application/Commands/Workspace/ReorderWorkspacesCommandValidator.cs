using FluentValidation;

namespace Identity.Application.Commands.Workspace;

/// <summary>
/// Validator for ReorderWorkspacesCommandValidator.
/// </summary>
public sealed class ReorderWorkspacesCommandValidator : AbstractValidator<ReorderWorkspacesCommand>
{
    public ReorderWorkspacesCommandValidator()
    {
            RuleFor(v => v.Id).NotNull();
            RuleFor(v => v.SortOrder).NotEmpty();
        }
}
