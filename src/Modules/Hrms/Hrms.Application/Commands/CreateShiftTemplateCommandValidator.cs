using FluentValidation;

namespace Hrms.Application.Commands;

public sealed class CreateShiftTemplateCommandValidator
    : AbstractValidator<CreateShiftTemplateCommand>
{
    public CreateShiftTemplateCommandValidator()
    {
        RuleFor(v => v.Code).NotEmpty().MaximumLength(50);
        RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Description).MaximumLength(1000).When(v => v.Description != null);
        RuleFor(v => v.StartTime).NotEmpty().WithMessage("Start time is required.");
        RuleFor(v => v.EndTime).NotEmpty().WithMessage("End time is required.");
        RuleFor(v => v.BreakMinutes).GreaterThanOrEqualTo(0);
        RuleFor(v => v.GraceLateMinutes).GreaterThanOrEqualTo(0);
        RuleFor(v => v.GraceEarlyDepartureMinutes).GreaterThanOrEqualTo(0);
    }
}
