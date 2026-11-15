using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for DeleteVenueProfileCommand.
/// </summary>
public sealed class DeleteVenueProfileCommandValidator
    : AbstractValidator<DeleteVenueProfileCommand>
{
    /// <summary>
    /// Initializes validation rules for <see cref="DeleteVenueProfileCommand"/>.
    /// </summary>
    public DeleteVenueProfileCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}
