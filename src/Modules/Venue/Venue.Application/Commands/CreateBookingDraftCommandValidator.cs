using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for CreateBookingDraftCommand.
/// </summary>
public sealed class CreateBookingDraftCommandValidator : AbstractValidator<CreateBookingDraftCommand>
{
    public CreateBookingDraftCommandValidator()
    {
            RuleFor(v => v.ResourceId).NotEmpty();
            RuleFor(v => v.CustomerPartyId).NotEmpty();
    }
}
