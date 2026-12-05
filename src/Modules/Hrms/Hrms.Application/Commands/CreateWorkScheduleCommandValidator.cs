using FluentValidation;

namespace Hrms.Application.Commands;

public sealed class CreateWorkScheduleCommandValidator
    : AbstractValidator<CreateWorkScheduleCommand>
{
    public CreateWorkScheduleCommandValidator()
    {
        RuleFor(v => v.Code).NotEmpty().MaximumLength(50);
        RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Description).MaximumLength(1000).When(v => v.Description != null);
        RuleFor(v => v.GraceLateMinutes).GreaterThanOrEqualTo(0);
        RuleFor(v => v.GraceEarlyDepartureMinutes).GreaterThanOrEqualTo(0);
        RuleFor(v => v.Days).NotEmpty().WithMessage("Schedule must include days definitions.");
    }
}
