using FluentValidation;

namespace Identity.Application.Commands.DashboardPreset;

/// <summary>
/// Validator for SaveDashboardPresetCommandValidator.
/// </summary>
public sealed class SaveDashboardPresetCommandValidator : AbstractValidator<SaveDashboardPresetCommand>
{
    public SaveDashboardPresetCommandValidator()
    {
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
        }
}
