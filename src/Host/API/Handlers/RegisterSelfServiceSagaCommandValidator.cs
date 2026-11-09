using FluentValidation;

namespace API.Handlers;

/// <summary>
/// Validator for RegisterSelfServiceSagaCommand.
/// </summary>
public sealed class RegisterSelfServiceSagaCommandValidator
    : AbstractValidator<RegisterSelfServiceSagaCommand>
{
    public RegisterSelfServiceSagaCommandValidator()
    {
        RuleFor(v => v.IpAddress).MaximumLength(200).When(v => v.IpAddress != null);
        RuleFor(v => v.UserAgent).MaximumLength(200).When(v => v.UserAgent != null);
        RuleFor(v => v.CfCountryHeader).MaximumLength(200).When(v => v.CfCountryHeader != null);
        RuleFor(v => v.XCountryCodeHeader)
            .MaximumLength(200)
            .When(v => v.XCountryCodeHeader != null);
        RuleFor(v => v.DebugCountryHeaderOrQuery)
            .MaximumLength(200)
            .When(v => v.DebugCountryHeaderOrQuery != null);
    }
}
