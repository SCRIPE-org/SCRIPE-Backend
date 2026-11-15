using Core.Application.Idempotency;
using FluentValidation;
using Venue.Application.Commands;

namespace Venue.Application.Validators;

/// <summary>
/// Validates reservation target, revocation reason length, and optional idempotency key bounds when revoking guest access.
/// </summary>
public sealed class RevokeGuestAccessCommandValidator
    : AbstractValidator<RevokeGuestAccessCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RevokeGuestAccessCommandValidator"/> class.
    /// </summary>
    public RevokeGuestAccessCommandValidator()
    {
        RuleFor(x => x.EncryptedReservationId).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(500);
        RuleFor(x => x.IdempotencyKey)
            .MaximumLength(IdempotencyConstants.MaxKeyLength)
            .When(x => !string.IsNullOrEmpty(x.IdempotencyKey));
    }
}
