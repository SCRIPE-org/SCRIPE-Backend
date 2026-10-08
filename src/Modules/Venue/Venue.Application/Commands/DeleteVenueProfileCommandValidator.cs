using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for DeleteVenueProfileCommandValidator.
/// </summary>
public sealed class DeleteVenueProfileCommandValidator : AbstractValidator<DeleteVenueProfileCommand>
{
    public DeleteVenueProfileCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}
