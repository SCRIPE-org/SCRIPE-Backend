using FluentValidation;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Validates ToggleWorkspacePinCommand input before reaching the handler.
/// </summary>
public sealed class ToggleWorkspacePinCommandValidator : AbstractValidator<ToggleWorkspacePinCommand>
{
    public ToggleWorkspacePinCommandValidator()
    {
        RuleFor(x => x.WorkspaceKey)
            .NotEmpty().WithMessage("WorkspaceKey is required.")
            .MaximumLength(100).WithMessage("WorkspaceKey must not exceed 100 characters.")
            .Matches(@"^[a-z0-9\-]+$").WithMessage("WorkspaceKey must be a lowercase slug (letters, digits, hyphens).");
    }
}
