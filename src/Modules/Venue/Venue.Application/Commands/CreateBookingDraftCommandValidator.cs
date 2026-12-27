using Core.Application.Idempotency;
using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for CreateBookingDraftCommand.
/// </summary>
public sealed class CreateBookingDraftCommandValidator
    : AbstractValidator<CreateBookingDraftCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CreateBookingDraftCommandValidator"/> class.
    /// </summary>
    public CreateBookingDraftCommandValidator()
    {
        RuleFor(v => v.ResourceId).NotEmpty();
        RuleFor(v => v.CustomerContactId).NotEmpty();
        RuleFor(v => v.IdempotencyKey)
            .MaximumLength(IdempotencyConstants.MaxKeyLength)
            .When(v => !string.IsNullOrEmpty(v.IdempotencyKey));
    }
}
