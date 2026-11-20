using FluentValidation;

namespace Identity.Application.Commands.DashboardPreset;

/// <summary>
/// Validator for ApplyDashboardPresetCommand.
/// </summary>
public sealed class ApplyDashboardPresetCommandValidator
    : AbstractValidator<ApplyDashboardPresetCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ApplyDashboardPresetCommandValidator"/> class.
    /// </summary>
    public ApplyDashboardPresetCommandValidator()
    {
        RuleFor(v => v.PresetId).NotEmpty();
    }
}
