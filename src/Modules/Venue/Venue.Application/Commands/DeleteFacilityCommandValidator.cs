using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for DeleteFacilityCommandValidator.
/// </summary>
public sealed class DeleteFacilityCommandValidator : AbstractValidator<DeleteFacilityCommand>
{
    public DeleteFacilityCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}
