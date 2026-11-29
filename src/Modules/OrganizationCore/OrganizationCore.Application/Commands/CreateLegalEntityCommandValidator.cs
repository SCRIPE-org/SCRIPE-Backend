using FluentValidation;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Validator for CreateLegalEntityCommand.
/// </summary>
public sealed class CreateLegalEntityCommandValidator : AbstractValidator<CreateLegalEntityCommand>
{
    public CreateLegalEntityCommandValidator()
    {
        RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
        RuleFor(v => v.RegistrationNumber)
            .MaximumLength(200)
            .When(v => v.RegistrationNumber != null);
        RuleFor(v => v.Country).NotEmpty().MaximumLength(200);
        RuleFor(v => v.DefaultTimeZone).MaximumLength(200).When(v => v.DefaultTimeZone != null);
    }
}
