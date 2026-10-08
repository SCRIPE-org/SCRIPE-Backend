using FluentValidation;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Validator for UpdateSiteCommand.
/// </summary>
public sealed class UpdateSiteCommandValidator : AbstractValidator<UpdateSiteCommand>
{
    public UpdateSiteCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Address).MaximumLength(200).When(v => v.Address != null);
            RuleFor(v => v.TimeZone).MaximumLength(200).When(v => v.TimeZone != null);
    }
}
