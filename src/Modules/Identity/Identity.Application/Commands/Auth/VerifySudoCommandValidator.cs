using Core.Application.Idempotency;
using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validates <see cref="VerifySudoCommand"/> factor selection and payload limits.
/// </summary>
public sealed class VerifySudoCommandValidator : AbstractValidator<VerifySudoCommand>
{
    private static readonly string[] AllowedMethods = ["passkey", "totp", "password"];

    /// <summary>
    /// Initializes validation rules for <see cref="VerifySudoCommand"/>.
    /// </summary>
    public VerifySudoCommandValidator()
    {
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(v => v.Request).NotNull();
        RuleFor(v => v.Request.Method)
            .NotEmpty()
            .Must(m =>
                !string.IsNullOrWhiteSpace(m)
                && AllowedMethods.Contains(m.Trim().ToLowerInvariant())
            )
            .WithMessage("Sudo verification method must be 'passkey', 'totp', or 'password'.")
            .When(v => v.Request is not null);
    }
}
