using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for RevokeRefreshTokenCommand.
/// </summary>
public sealed class RevokeRefreshTokenCommandValidator
    : AbstractValidator<RevokeRefreshTokenCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RevokeRefreshTokenCommandValidator"/> class.
    /// </summary>
    public RevokeRefreshTokenCommandValidator()
    {
        RuleFor(v => v.RefreshToken).NotEmpty().MaximumLength(200);
    }
}
