using FluentValidation;

namespace Core.Application.Features.Notification.Commands;

/// <summary>
/// Validator for UpdatePreferencesCommandValidator.
/// </summary>
public sealed class UpdatePreferencesCommandValidator : AbstractValidator<UpdatePreferencesCommand>
{
    public UpdatePreferencesCommandValidator()
    {
            RuleFor(v => v.UserId).NotEmpty();
            RuleFor(v => v.Preferences).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
