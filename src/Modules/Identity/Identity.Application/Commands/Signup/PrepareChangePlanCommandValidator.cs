using FluentValidation;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Validator for PrepareChangePlanCommand.
/// </summary>
public sealed class PrepareChangePlanCommandValidator : AbstractValidator<PrepareChangePlanCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PrepareChangePlanCommandValidator"/> class.
    /// </summary>
    public PrepareChangePlanCommandValidator()
    {
        RuleFor(v => v.SignupRef).NotEmpty().MaximumLength(200);
    }
}
