using Core.Application.Idempotency;
using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for RevokeSessionCommand.
/// </summary>
public sealed class RevokeSessionCommandValidator : AbstractValidator<RevokeSessionCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RevokeSessionCommandValidator"/> class.
    /// </summary>
    public RevokeSessionCommandValidator()
    {
        RuleFor(v => v.AdminId).NotEmpty();
        RuleFor(v => v.TokenId).NotEmpty();
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
    }
}
