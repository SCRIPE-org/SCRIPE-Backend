using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for UpdateFacilityCommand.
/// </summary>
public sealed class UpdateFacilityCommandValidator : AbstractValidator<UpdateFacilityCommand>
{
    /// <summary>
    /// Initializes validation rules for <see cref="UpdateFacilityCommand"/>.
    /// </summary>
    public UpdateFacilityCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
    }
}
