using Core.Application.Idempotency;
using FluentValidation;
using Venue.Application.Commands;

namespace Venue.Application.Validators;

/// <summary>
/// Validates reservation target, recipient email format, and optional idempotency key bounds for dispatching guest access links.
/// </summary>
public sealed class SendGuestLinkCommandValidator : AbstractValidator<SendGuestLinkCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SendGuestLinkCommandValidator"/> class.
    /// </summary>
    public SendGuestLinkCommandValidator()
    {
        RuleFor(x => x.EncryptedReservationId).NotEmpty();
        RuleFor(x => x.RecipientEmail)
            .NotEmpty()
            .WithMessage("A recipient email address is required.")
            .MaximumLength(320)
            .EmailAddress();
        RuleFor(x => x.IdempotencyKey)
            .MaximumLength(IdempotencyConstants.MaxKeyLength)
            .When(x => !string.IsNullOrEmpty(x.IdempotencyKey));
    }
}
