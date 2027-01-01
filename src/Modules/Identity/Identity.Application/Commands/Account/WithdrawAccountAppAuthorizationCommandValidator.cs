using FluentValidation;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Validates <see cref="WithdrawAccountAppAuthorizationCommand"/>.
/// </summary>
public sealed class WithdrawAccountAppAuthorizationCommandValidator
    : AbstractValidator<WithdrawAccountAppAuthorizationCommand>
{
    /// <summary>Initializes validation rules for app authorization withdrawal.</summary>
    public WithdrawAccountAppAuthorizationCommandValidator()
    {
        RuleFor(x => x.AuthorizationId)
            .NotEmpty()
            .WithMessage("Authorization ID is required.")
            .MaximumLength(128)
            .WithMessage("Authorization ID exceeds the maximum length.");
    }
}
