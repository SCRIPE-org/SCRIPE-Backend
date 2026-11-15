using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for CreateFacilityCommand.
/// </summary>
public sealed class CreateFacilityCommandValidator : AbstractValidator<CreateFacilityCommand>
{
    /// <summary>
    /// Initializes validation rules for <see cref="CreateFacilityCommand"/>.
    /// </summary>
    public CreateFacilityCommandValidator()
    {
        RuleFor(v => v.VenueProfileId).NotEmpty();
        RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
    }
}
