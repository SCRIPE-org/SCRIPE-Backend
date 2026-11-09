using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for DeleteVenueProfileCommand.
/// </summary>
public sealed class DeleteVenueProfileCommandValidator
    : AbstractValidator<DeleteVenueProfileCommand>
{
    public DeleteVenueProfileCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}
