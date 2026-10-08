using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for RevokeSessionCommandValidator.
/// </summary>
public sealed class RevokeSessionCommandValidator : AbstractValidator<RevokeSessionCommand>
{
    public RevokeSessionCommandValidator()
    {
            RuleFor(v => v.AdminId).NotEmpty();
            RuleFor(v => v.TokenId).NotEmpty().MaximumLength(200);
        }
}
