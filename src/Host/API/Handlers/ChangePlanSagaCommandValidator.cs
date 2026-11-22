using FluentValidation;

namespace API.Handlers;

/// <summary>
/// Validator for ChangePlanSagaCommand.
/// </summary>
public sealed class ChangePlanSagaCommandValidator : AbstractValidator<ChangePlanSagaCommand>
{
    public ChangePlanSagaCommandValidator()
    {
        RuleFor(v => v.SignupRef).NotEmpty().MaximumLength(200);
        RuleFor(v => v.NewEditionId).NotEmpty();
        RuleFor(v => v.BillingCycle).MaximumLength(200).When(v => v.BillingCycle != null);
        RuleFor(v => v.SubmittedCurrency).MaximumLength(200).When(v => v.SubmittedCurrency != null);
        RuleFor(v => v.IpAddress).MaximumLength(200).When(v => v.IpAddress != null);
        RuleFor(v => v.CfCountryHeader).MaximumLength(200).When(v => v.CfCountryHeader != null);
        RuleFor(v => v.XCountryCodeHeader)
            .MaximumLength(200)
            .When(v => v.XCountryCodeHeader != null);
        RuleFor(v => v.DebugCountryHeaderOrQuery)
            .MaximumLength(200)
            .When(v => v.DebugCountryHeaderOrQuery != null);
    }
}
