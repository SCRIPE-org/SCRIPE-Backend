using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for CreateVenueProfileCommandValidator.
/// </summary>
public sealed class CreateVenueProfileCommandValidator : AbstractValidator<CreateVenueProfileCommand>
{
    public CreateVenueProfileCommandValidator()
    {
            RuleFor(v => v.SiteId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(200);
        }
}
