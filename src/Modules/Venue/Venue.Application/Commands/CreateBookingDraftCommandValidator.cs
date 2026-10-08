using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for CreateBookingDraftCommandValidator.
/// </summary>
public sealed class CreateBookingDraftCommandValidator : AbstractValidator<CreateBookingDraftCommand>
{
    public CreateBookingDraftCommandValidator()
    {
            RuleFor(v => v.ResourceId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.CustomerPartyId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.BookerPartyId).MaximumLength(200);
            RuleFor(v => v.PayerPartyId).MaximumLength(200);
            RuleFor(v => v.RequestedStartUtc).NotNull();
            RuleFor(v => v.RequestedEndUtc).NotNull();
            RuleFor(v => v.Quantity).NotEmpty();
        }
}
