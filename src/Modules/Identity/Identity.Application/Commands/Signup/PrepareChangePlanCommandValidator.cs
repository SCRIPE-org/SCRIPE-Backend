using FluentValidation;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Validator for PrepareChangePlanCommandValidator.
/// </summary>
public sealed class PrepareChangePlanCommandValidator : AbstractValidator<PrepareChangePlanCommand>
{
    public PrepareChangePlanCommandValidator()
    {
            RuleFor(v => v.SignupRef).NotEmpty().MaximumLength(200);
        }
}
