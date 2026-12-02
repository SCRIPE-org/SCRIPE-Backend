using FluentValidation;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Validator for UpdateLegalEntityCommand.
/// </summary>
public sealed class UpdateLegalEntityCommandValidator : AbstractValidator<UpdateLegalEntityCommand>
{
    public UpdateLegalEntityCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
        RuleFor(v => v.RegistrationNumber)
            .MaximumLength(200)
            .When(v => v.RegistrationNumber != null);
        RuleFor(v => v.Country).NotEmpty().MaximumLength(200);
        RuleFor(v => v.DefaultTimeZone).MaximumLength(200).When(v => v.DefaultTimeZone != null);
    }
}
