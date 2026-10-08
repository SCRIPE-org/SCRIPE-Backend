using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for DeleteStaffAvailabilityCommandValidator.
/// </summary>
public sealed class DeleteStaffAvailabilityCommandValidator : AbstractValidator<DeleteStaffAvailabilityCommand>
{
    public DeleteStaffAvailabilityCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}
