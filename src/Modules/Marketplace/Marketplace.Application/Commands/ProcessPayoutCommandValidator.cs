using FluentValidation;

namespace Marketplace.Application.Commands;

/// <summary>
/// Validator for ProcessPayoutCommandValidator.
/// </summary>
public sealed class ProcessPayoutCommandValidator : AbstractValidator<ProcessPayoutCommand>
{
    public ProcessPayoutCommandValidator()
    {
            RuleFor(v => v.PayoutId).NotEmpty();
            RuleFor(v => v.ID).NotNull();
        }
}
