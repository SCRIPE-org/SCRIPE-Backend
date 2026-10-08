using FluentValidation;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Validator for UpdateLegalEntityCommandValidator.
/// </summary>
public sealed class UpdateLegalEntityCommandValidator : AbstractValidator<UpdateLegalEntityCommand>
{
    public UpdateLegalEntityCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.RegistrationNumber).MaximumLength(200);
            RuleFor(v => v.Country).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DefaultTimeZone).MaximumLength(200);
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
