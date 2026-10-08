using FluentValidation;

namespace Core.Application.Features.Notification.Commands;

/// <summary>
/// Validator for MarkAllAsReadCommand.
/// </summary>
public sealed class MarkAllAsReadCommandValidator : AbstractValidator<MarkAllAsReadCommand>
{
    public MarkAllAsReadCommandValidator()
    {
            RuleFor(v => v.UserId).NotEmpty();
    }
}
