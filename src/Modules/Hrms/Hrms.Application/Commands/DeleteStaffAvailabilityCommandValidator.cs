using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for DeleteStaffAvailabilityCommand.
/// </summary>
public sealed class DeleteStaffAvailabilityCommandValidator : AbstractValidator<DeleteStaffAvailabilityCommand>
{
    public DeleteStaffAvailabilityCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}
