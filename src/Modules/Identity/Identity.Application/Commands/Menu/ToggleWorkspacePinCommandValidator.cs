using FluentValidation;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Validates ToggleWorkspacePinCommand input before reaching the handler.
/// </summary>
public sealed class ToggleWorkspacePinCommandValidator : AbstractValidator<ToggleWorkspacePinCommand>
{
    public ToggleWorkspacePinCommandValidator()
    {
            RuleFor(v => v.WorkspaceKey).NotEmpty().MaximumLength(200);
        }
}
