using FluentValidation;

namespace Identity.Application.Commands.Permission;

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
