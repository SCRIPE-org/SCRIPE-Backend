using FluentValidation;

namespace Identity.Application.Commands.DashboardPreset;

/// <summary>
/// Validator for DeleteDashboardPresetCommandValidator.
/// </summary>
public sealed class DeleteDashboardPresetCommandValidator : AbstractValidator<DeleteDashboardPresetCommand>
{
    public DeleteDashboardPresetCommandValidator()
    {
            RuleFor(v => v.PresetId).NotEmpty().MaximumLength(200);
        }
}
