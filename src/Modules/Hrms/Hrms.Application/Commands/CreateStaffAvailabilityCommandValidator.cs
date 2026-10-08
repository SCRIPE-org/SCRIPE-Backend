using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for CreateStaffAvailabilityCommand.
/// </summary>
public sealed class CreateStaffAvailabilityCommandValidator : AbstractValidator<CreateStaffAvailabilityCommand>
{
    public CreateStaffAvailabilityCommandValidator()
    {
            RuleFor(v => v.StaffMemberId).NotEmpty();
            RuleFor(v => v.StartTime).NotEmpty().MaximumLength(200);
            RuleFor(v => v.EndTime).NotEmpty().MaximumLength(200);
    }
}
