using FluentValidation;

namespace Identity.Application.Commands.DashboardPreset;

/// <summary>
/// Validator for ApplyDashboardPresetCommand.
/// </summary>
public sealed class ApplyDashboardPresetCommandValidator
    : AbstractValidator<ApplyDashboardPresetCommand>
{
    public ApplyDashboardPresetCommandValidator()
    {
        RuleFor(v => v.PresetId).NotEmpty();
    }
}
