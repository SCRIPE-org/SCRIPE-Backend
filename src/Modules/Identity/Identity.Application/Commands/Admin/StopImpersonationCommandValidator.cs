using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Validator for StopImpersonationCommand.
/// </summary>
public sealed class StopImpersonationCommandValidator : AbstractValidator<StopImpersonationCommand>
{
    public StopImpersonationCommandValidator()
    {
            RuleFor(v => v.RefreshToken).NotEmpty().MaximumLength(200);
    }
}
