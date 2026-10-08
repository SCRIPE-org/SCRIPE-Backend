using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for DeleteMaintenanceBlockCommand.
/// </summary>
public sealed class DeleteMaintenanceBlockCommandValidator : AbstractValidator<DeleteMaintenanceBlockCommand>
{
    public DeleteMaintenanceBlockCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.RowVersion).NotNull();
    }
}
