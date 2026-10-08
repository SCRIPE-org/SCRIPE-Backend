using FluentValidation;

namespace Marketplace.Application.Commands;

/// <summary>
/// Validator for RetryFailedPayoutCommandValidator.
/// </summary>
public sealed class RetryFailedPayoutCommandValidator : AbstractValidator<RetryFailedPayoutCommand>
{
    public RetryFailedPayoutCommandValidator()
    {
            RuleFor(v => v.PayoutId).NotEmpty();
            RuleFor(v => v.ID).NotNull();
        }
}
