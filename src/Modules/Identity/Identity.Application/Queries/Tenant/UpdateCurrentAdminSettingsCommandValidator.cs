using FluentValidation;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Validator for UpdateCurrentAdminSettingsCommand.
/// </summary>
public sealed class UpdateCurrentAdminSettingsCommandValidator
    : AbstractValidator<UpdateCurrentAdminSettingsCommand>
{
    public UpdateCurrentAdminSettingsCommandValidator()
    {
        RuleFor(v => v.AdminSettingsJson)
            .MaximumLength(100_000)
            .When(v => v.AdminSettingsJson != null);
    }
}
