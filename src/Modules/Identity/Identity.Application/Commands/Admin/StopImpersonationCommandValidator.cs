using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Validator for StopImpersonationCommand.
/// </summary>
public sealed class StopImpersonationCommandValidator : AbstractValidator<StopImpersonationCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="StopImpersonationCommandValidator"/> class.
    /// </summary>
    public StopImpersonationCommandValidator()
    {
        RuleFor(v => v.RefreshToken).NotEmpty().MaximumLength(200);
    }
}
