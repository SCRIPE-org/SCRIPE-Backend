using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for <see cref="UpdateMaintenanceBlockCommand"/>.
/// </summary>
public sealed class UpdateMaintenanceBlockCommandValidator
    : AbstractValidator<UpdateMaintenanceBlockCommand>
{
    /// <summary>
    /// Initializes validation rules for updating a maintenance block window.
    /// </summary>
    public UpdateMaintenanceBlockCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.TimeZoneId).NotEmpty();
        RuleFor(v => v.Reason).NotEmpty().MaximumLength(200);
        RuleFor(v => v.ExpectedVersion).GreaterThan(0);
        RuleFor(v => v.RowVersion).Must(rv => rv is null || rv.Length > 0);
    }
}
