using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for DeleteFacilityResourceProfileCommand.
/// </summary>
public sealed class DeleteFacilityResourceProfileCommandValidator
    : AbstractValidator<DeleteFacilityResourceProfileCommand>
{
    public DeleteFacilityResourceProfileCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}
