using FluentValidation;

namespace Identity.Application.Commands.DashboardPreset;

/// <summary>
/// Validator for SaveDashboardPresetCommand.
/// </summary>
public sealed class SaveDashboardPresetCommandValidator
    : AbstractValidator<SaveDashboardPresetCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SaveDashboardPresetCommandValidator"/> class.
    /// </summary>
    public SaveDashboardPresetCommandValidator()
    {
        RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
        RuleFor(v => v.Category).MaximumLength(200).When(v => v.Category != null);
        RuleFor(v => v.AccentColor).MaximumLength(200).When(v => v.AccentColor != null);
        RuleFor(v => v.TagsJson).MaximumLength(200).When(v => v.TagsJson != null);
    }
}
