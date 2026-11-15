using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for <see cref="DeleteMaintenanceBlockCommand"/>.
/// </summary>
public sealed class DeleteMaintenanceBlockCommandValidator
    : AbstractValidator<DeleteMaintenanceBlockCommand>
{
    /// <summary>
    /// Initializes validation rules for deleting a maintenance block window.
    /// </summary>
    public DeleteMaintenanceBlockCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.ExpectedVersion).GreaterThan(0);
        RuleFor(v => v.RowVersion).Must(rv => rv is null || rv.Length > 0);
    }
}
