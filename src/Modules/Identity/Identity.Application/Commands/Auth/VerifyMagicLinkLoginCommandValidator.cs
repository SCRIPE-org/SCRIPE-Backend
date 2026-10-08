using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for VerifyMagicLinkLoginCommandValidator.
/// </summary>
public sealed class VerifyMagicLinkLoginCommandValidator : AbstractValidator<VerifyMagicLinkLoginCommand>
{
    public VerifyMagicLinkLoginCommandValidator()
    {
            RuleFor(v => v.Token).NotEmpty().MaximumLength(200);
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
        }
}
