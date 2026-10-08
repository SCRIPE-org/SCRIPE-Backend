using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for RevokeRefreshTokenCommand.
/// </summary>
public sealed class RevokeRefreshTokenCommandValidator : AbstractValidator<RevokeRefreshTokenCommand>
{
    public RevokeRefreshTokenCommandValidator()
    {
            RuleFor(v => v.RefreshToken).NotEmpty().MaximumLength(200);
    }
}
