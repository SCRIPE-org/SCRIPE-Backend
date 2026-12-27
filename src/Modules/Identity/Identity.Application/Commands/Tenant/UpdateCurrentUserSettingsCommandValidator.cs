using FluentValidation;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Validator for UpdateCurrentUserSettingsCommand.
/// </summary>
public sealed class UpdateCurrentUserSettingsCommandValidator
    : AbstractValidator<UpdateCurrentUserSettingsCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateCurrentUserSettingsCommandValidator"/> class.
    /// </summary>
    public UpdateCurrentUserSettingsCommandValidator()
    {
        RuleFor(v => v.UserSettingsJson)
            .MaximumLength(10000)
            .When(v => v.UserSettingsJson != null);
    }
}
