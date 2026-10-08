using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for CreateFacilityCommandValidator.
/// </summary>
public sealed class CreateFacilityCommandValidator : AbstractValidator<CreateFacilityCommand>
{
    public CreateFacilityCommandValidator()
    {
            RuleFor(v => v.VenueProfileId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(200);
        }
}
