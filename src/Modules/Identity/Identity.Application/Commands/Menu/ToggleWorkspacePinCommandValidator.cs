using FluentValidation;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Validator for ToggleWorkspacePinCommand.
/// </summary>
public sealed class ToggleWorkspacePinCommandValidator
    : AbstractValidator<ToggleWorkspacePinCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ToggleWorkspacePinCommandValidator"/> class.
    /// </summary>
    public ToggleWorkspacePinCommandValidator()
    {
        RuleFor(v => v.WorkspaceKey).NotEmpty().MaximumLength(200);
    }
}
