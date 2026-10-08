using FluentValidation;

namespace Core.Application.Features.Notification.Commands;

/// <summary>
/// Validator for DeleteNotificationCommandValidator.
/// </summary>
public sealed class DeleteNotificationCommandValidator : AbstractValidator<DeleteNotificationCommand>
{
    public DeleteNotificationCommandValidator()
    {
            RuleFor(v => v.NotificationId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.UserId).NotEmpty();
        }
}
