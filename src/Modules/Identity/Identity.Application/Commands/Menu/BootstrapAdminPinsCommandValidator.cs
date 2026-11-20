using FluentValidation;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Validator for BootstrapAdminPinsCommand.
/// </summary>
public sealed class BootstrapAdminPinsCommandValidator
    : AbstractValidator<BootstrapAdminPinsCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BootstrapAdminPinsCommandValidator"/> class.
    /// </summary>
    public BootstrapAdminPinsCommandValidator()
    {
        // Specific rules were not generated
    }
}
