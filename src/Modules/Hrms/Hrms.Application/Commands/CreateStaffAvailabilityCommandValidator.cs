using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for CreateStaffAvailabilityCommandValidator.
/// </summary>
public sealed class CreateStaffAvailabilityCommandValidator : AbstractValidator<CreateStaffAvailabilityCommand>
{
    public CreateStaffAvailabilityCommandValidator()
    {
            RuleFor(v => v.StaffMemberId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DayOfWeek).NotEmpty();
            RuleFor(v => v.StartTime).NotEmpty().MaximumLength(200);
            RuleFor(v => v.EndTime).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IsAvailable).NotNull();
        }
}
