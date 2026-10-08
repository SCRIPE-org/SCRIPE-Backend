using FluentValidation;

namespace Core.Application.Features.Notification.Commands;

/// <summary>
/// Validator for SendNotificationCommand.
/// </summary>
public sealed class SendNotificationCommandValidator : AbstractValidator<SendNotificationCommand>
{
    public SendNotificationCommandValidator()
    {
            RuleFor(v => v.Title).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Body).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ActionUrl).MaximumLength(200).When(v => v.ActionUrl != null);
            RuleFor(v => v.MetadataJson).MaximumLength(200).When(v => v.MetadataJson != null);
    }
}
