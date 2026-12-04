using FluentValidation;

namespace Hrms.Application.Commands;

public sealed class UpdateWorkScheduleCommandValidator
    : AbstractValidator<UpdateWorkScheduleCommand>
{
    public UpdateWorkScheduleCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Description).MaximumLength(1000).When(v => v.Description != null);
        RuleFor(v => v.GraceLateMinutes).GreaterThanOrEqualTo(0);
        RuleFor(v => v.GraceEarlyDepartureMinutes).GreaterThanOrEqualTo(0);
        RuleFor(v => v.Days).NotEmpty().WithMessage("Schedule must include days definitions.");
    }
}
