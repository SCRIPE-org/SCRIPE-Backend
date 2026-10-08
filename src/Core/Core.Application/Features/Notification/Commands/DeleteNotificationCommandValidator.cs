using FluentValidation;

namespace Core.Application.Features.Notification.Commands;

/// <summary>
/// Validator for DeleteNotificationCommand.
/// </summary>
public sealed class DeleteNotificationCommandValidator : AbstractValidator<DeleteNotificationCommand>
{
    public DeleteNotificationCommandValidator()
    {
            RuleFor(v => v.NotificationId).NotEmpty();
            RuleFor(v => v.UserId).NotEmpty();
    }
}
