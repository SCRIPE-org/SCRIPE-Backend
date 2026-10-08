using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for ExternalLoginCommandValidator.
/// </summary>
public sealed class ExternalLoginCommandValidator : AbstractValidator<ExternalLoginCommand>
{
    public ExternalLoginCommandValidator()
    {
            RuleFor(v => v.Provider).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Token).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DeviceInfo).MaximumLength(200);
            RuleFor(v => v.IpAddress).MaximumLength(200);
        }
}
