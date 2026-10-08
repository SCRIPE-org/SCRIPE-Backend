using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for UpdateMaintenanceBlockCommand.
/// </summary>
public sealed class UpdateMaintenanceBlockCommandValidator : AbstractValidator<UpdateMaintenanceBlockCommand>
{
    public UpdateMaintenanceBlockCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.TimeZoneId).NotEmpty();
            RuleFor(v => v.Reason).NotEmpty().MaximumLength(200);
            RuleFor(v => v.RowVersion).NotNull();
    }
}
