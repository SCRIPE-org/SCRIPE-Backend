using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for DeleteFacilityResourceProfileCommand.
/// </summary>
public sealed class DeleteFacilityResourceProfileCommandValidator
    : AbstractValidator<DeleteFacilityResourceProfileCommand>
{
    /// <summary>
    /// Initializes validation rules for <see cref="DeleteFacilityResourceProfileCommand"/>.
    /// </summary>
    public DeleteFacilityResourceProfileCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}
