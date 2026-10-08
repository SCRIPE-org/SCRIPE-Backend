using FluentValidation;

namespace Core.Application.Features.Notification.Commands;

/// <summary>
/// Validator for MarkAsReadCommand.
/// </summary>
public sealed class MarkAsReadCommandValidator : AbstractValidator<MarkAsReadCommand>
{
    public MarkAsReadCommandValidator()
    {
            RuleFor(v => v.NotificationId).NotEmpty();
            RuleFor(v => v.UserId).NotEmpty();
    }
}
