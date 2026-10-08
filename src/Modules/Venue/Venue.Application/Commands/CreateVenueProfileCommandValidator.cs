using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for CreateVenueProfileCommand.
/// </summary>
public sealed class CreateVenueProfileCommandValidator : AbstractValidator<CreateVenueProfileCommand>
{
    public CreateVenueProfileCommandValidator()
    {
            RuleFor(v => v.SiteId).NotEmpty();
            RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
    }
}
