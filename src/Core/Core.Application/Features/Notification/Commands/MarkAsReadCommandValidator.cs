using FluentValidation;

namespace Core.Application.Features.Notification.Commands;

/// <summary>
/// Validator for MarkAsReadCommandValidator.
/// </summary>
public sealed class MarkAsReadCommandValidator : AbstractValidator<MarkAsReadCommand>
{
    public MarkAsReadCommandValidator()
    {
            RuleFor(v => v.NotificationId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.UserId).NotEmpty();
        }
}
