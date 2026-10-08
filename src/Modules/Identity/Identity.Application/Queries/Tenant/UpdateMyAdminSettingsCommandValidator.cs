using FluentValidation;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Validator for UpdateMyAdminSettingsCommandValidator.
/// </summary>
public sealed class UpdateMyAdminSettingsCommandValidator : AbstractValidator<UpdateMyAdminSettingsCommand>
{
    public UpdateMyAdminSettingsCommandValidator()
    {
            RuleFor(v => v.null).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
