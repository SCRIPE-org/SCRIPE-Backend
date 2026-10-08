using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for DeleteFacilityResourceProfileCommandValidator.
/// </summary>
public sealed class DeleteFacilityResourceProfileCommandValidator : AbstractValidator<DeleteFacilityResourceProfileCommand>
{
    public DeleteFacilityResourceProfileCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}
