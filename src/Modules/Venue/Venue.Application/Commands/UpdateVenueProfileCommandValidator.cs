using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for UpdateVenueProfileCommandValidator.
/// </summary>
public sealed class UpdateVenueProfileCommandValidator : AbstractValidator<UpdateVenueProfileCommand>
{
    public UpdateVenueProfileCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(200);
            RuleFor(v => v.IsActive).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
