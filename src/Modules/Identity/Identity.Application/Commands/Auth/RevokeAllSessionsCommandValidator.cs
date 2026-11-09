using Core.Application.Idempotency;
using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for RevokeAllSessionsCommand.
/// </summary>
public sealed class RevokeAllSessionsCommandValidator : AbstractValidator<RevokeAllSessionsCommand>
{
    public RevokeAllSessionsCommandValidator()
    {
        RuleFor(v => v.AdminId).NotEmpty();
        RuleFor(v => v.CurrentRefreshToken)
            .MaximumLength(200)
            .When(v => v.CurrentRefreshToken != null);
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
    }
}
