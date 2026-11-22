using FluentValidation;

namespace Identity.Application.Commands.DashboardPreset;

/// <summary>
/// Validator for DeleteDashboardPresetCommand.
/// </summary>
public sealed class DeleteDashboardPresetCommandValidator
    : AbstractValidator<DeleteDashboardPresetCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DeleteDashboardPresetCommandValidator"/> class.
    /// </summary>
    public DeleteDashboardPresetCommandValidator()
    {
        RuleFor(v => v.PresetId).NotEmpty();
    }
}
