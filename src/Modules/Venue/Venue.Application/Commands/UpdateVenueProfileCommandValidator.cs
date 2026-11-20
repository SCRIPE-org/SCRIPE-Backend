using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for UpdateVenueProfileCommand.
/// </summary>
public sealed class UpdateVenueProfileCommandValidator
    : AbstractValidator<UpdateVenueProfileCommand>
{
    /// <summary>
    /// Initializes validation rules for <see cref="UpdateVenueProfileCommand"/>.
    /// </summary>
    public UpdateVenueProfileCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
    }
}
