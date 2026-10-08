using FluentValidation;

namespace Core.Application.Features.Notification.Commands;

/// <summary>
/// Validator for MarkAllAsReadCommandValidator.
/// </summary>
public sealed class MarkAllAsReadCommandValidator : AbstractValidator<MarkAllAsReadCommand>
{
    public MarkAllAsReadCommandValidator()
    {
            RuleFor(v => v.UserId).NotEmpty();
        }
}
