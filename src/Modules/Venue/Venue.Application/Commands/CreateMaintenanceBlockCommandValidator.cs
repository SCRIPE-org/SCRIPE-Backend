using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for CreateMaintenanceBlockCommand.
/// </summary>
public sealed class CreateMaintenanceBlockCommandValidator
    : AbstractValidator<CreateMaintenanceBlockCommand>
{
    /// <summary>
    /// Initializes validation rules for <see cref="CreateMaintenanceBlockCommand"/>.
    /// </summary>
    public CreateMaintenanceBlockCommandValidator()
    {
        RuleFor(v => v.ResourceId).NotEmpty();
        RuleFor(v => v.TimeZoneId).NotEmpty();
        RuleFor(v => v.Reason).NotEmpty().MaximumLength(200);
    }
}
