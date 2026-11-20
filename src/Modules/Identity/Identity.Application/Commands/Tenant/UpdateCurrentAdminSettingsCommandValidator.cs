using FluentValidation;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Validator for UpdateCurrentAdminSettingsCommand.
/// </summary>
public sealed class UpdateCurrentAdminSettingsCommandValidator
    : AbstractValidator<UpdateCurrentAdminSettingsCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateCurrentAdminSettingsCommandValidator"/> class.
    /// </summary>
    public UpdateCurrentAdminSettingsCommandValidator()
    {
        RuleFor(v => v.AdminSettingsJson)
            .MaximumLength(100_000)
            .When(v => v.AdminSettingsJson != null);
    }
}
