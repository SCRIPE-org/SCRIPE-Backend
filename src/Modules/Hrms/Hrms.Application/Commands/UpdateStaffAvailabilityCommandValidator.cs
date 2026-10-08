using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for UpdateStaffAvailabilityCommandValidator.
/// </summary>
public sealed class UpdateStaffAvailabilityCommandValidator : AbstractValidator<UpdateStaffAvailabilityCommand>
{
    public UpdateStaffAvailabilityCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.StaffMemberId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DayOfWeek).NotEmpty();
            RuleFor(v => v.StartTime).NotEmpty().MaximumLength(200);
            RuleFor(v => v.EndTime).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IsAvailable).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
