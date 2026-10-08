using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for DeleteMaintenanceBlockCommandValidator.
/// </summary>
public sealed class DeleteMaintenanceBlockCommandValidator : AbstractValidator<DeleteMaintenanceBlockCommand>
{
    public DeleteMaintenanceBlockCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ExpectedVersion).NotEmpty();
            RuleFor(v => v.default!).NotNull();
        }
}
