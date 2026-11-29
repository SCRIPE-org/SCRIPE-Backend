using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for DeleteFacilityCommand.
/// </summary>
public sealed class DeleteFacilityCommandValidator : AbstractValidator<DeleteFacilityCommand>
{
    /// <summary>
    /// Initializes validation rules for <see cref="DeleteFacilityCommand"/>.
    /// </summary>
    public DeleteFacilityCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}
