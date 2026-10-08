using FluentValidation;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Validator for BootstrapAdminPinsCommandValidator.
/// </summary>
public sealed class BootstrapAdminPinsCommandValidator : AbstractValidator<BootstrapAdminPinsCommand>
{
    public BootstrapAdminPinsCommandValidator()
    {
        // No properties to validate
    }
}
