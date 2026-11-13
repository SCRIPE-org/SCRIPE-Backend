using FluentValidation;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Validator for UpdateMyAdminSettingsCommand.
/// </summary>
public sealed class UpdateMyAdminSettingsCommandValidator
    : AbstractValidator<UpdateMyAdminSettingsCommand>
{
    public UpdateMyAdminSettingsCommandValidator()
    {
        RuleFor(v => v.AdminSettingsJson)
            .MaximumLength(100_000)
            .When(v => v.AdminSettingsJson != null);
    }
}
