using FluentValidation;

namespace Core.Application.Features.Notification.Commands;

/// <summary>
/// Validator for SendNotificationCommandValidator.
/// </summary>
public sealed class SendNotificationCommandValidator : AbstractValidator<SendNotificationCommand>
{
    public SendNotificationCommandValidator()
    {
            RuleFor(v => v.Title).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Body).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Target).NotNull();
            RuleFor(v => v.NotificationType.Info).NotNull();
            RuleFor(v => v.NotificationCategory.General).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
        }
}
