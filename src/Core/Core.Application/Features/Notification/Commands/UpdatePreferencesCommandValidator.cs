using FluentValidation;

namespace Core.Application.Features.Notification.Commands;

/// <summary>
/// Validator for UpdatePreferencesCommand.
/// </summary>
public sealed class UpdatePreferencesCommandValidator : AbstractValidator<UpdatePreferencesCommand>
{
    public UpdatePreferencesCommandValidator()
    {
            RuleFor(v => v.UserId).NotEmpty();
            RuleFor(v => v.Preferences).NotNull();
    }
}
