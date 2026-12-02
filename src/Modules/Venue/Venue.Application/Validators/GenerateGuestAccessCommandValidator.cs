using Core.Application.Idempotency;
using FluentValidation;
using Venue.Application.Commands;

namespace Venue.Application.Validators;

/// <summary>
/// Validates reservation target and optional idempotency key bounds for generating guest access links.
/// </summary>
public sealed class GenerateGuestAccessCommandValidator
    : AbstractValidator<GenerateGuestAccessCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="GenerateGuestAccessCommandValidator"/> class.
    /// </summary>
    public GenerateGuestAccessCommandValidator()
    {
        RuleFor(x => x.EncryptedReservationId).NotEmpty();
        RuleFor(x => x.IdempotencyKey)
            .MaximumLength(IdempotencyConstants.MaxKeyLength)
            .When(x => !string.IsNullOrEmpty(x.IdempotencyKey));
    }
}
