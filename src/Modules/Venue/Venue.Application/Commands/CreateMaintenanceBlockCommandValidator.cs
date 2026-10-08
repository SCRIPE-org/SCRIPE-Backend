using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for CreateMaintenanceBlockCommandValidator.
/// </summary>
public sealed class CreateMaintenanceBlockCommandValidator : AbstractValidator<CreateMaintenanceBlockCommand>
{
    public CreateMaintenanceBlockCommandValidator()
    {
            RuleFor(v => v.ResourceId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TimeZoneId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.StartLocal).NotNull();
            RuleFor(v => v.EndLocal).NotNull();
            RuleFor(v => v.HardBlock).NotNull();
            RuleFor(v => v.Reason).NotEmpty().MaximumLength(200);
        }
}
