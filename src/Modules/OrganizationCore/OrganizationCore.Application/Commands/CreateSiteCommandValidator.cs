using FluentValidation;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Validator for CreateSiteCommand.
/// </summary>
public sealed class CreateSiteCommandValidator : AbstractValidator<CreateSiteCommand>
{
    public CreateSiteCommandValidator()
    {
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Address).MaximumLength(200).When(v => v.Address != null);
            RuleFor(v => v.TimeZone).MaximumLength(200).When(v => v.TimeZone != null);
    }
}
