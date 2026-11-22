using Core.Application.Idempotency;
using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for RevokeAllSessionsCommand.
/// </summary>
public sealed class RevokeAllSessionsCommandValidator : AbstractValidator<RevokeAllSessionsCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RevokeAllSessionsCommandValidator"/> class.
    /// </summary>
    public RevokeAllSessionsCommandValidator()
    {
        RuleFor(v => v.AdminId).NotEmpty();
        RuleFor(v => v.CurrentRefreshToken)
            .MaximumLength(200)
            .When(v => v.CurrentRefreshToken != null);
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
    }
}
