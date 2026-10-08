using FluentValidation;

namespace Marketplace.Application.Commands;

/// <summary>
/// Validator for RetryFailedPayoutCommand.
/// </summary>
public sealed class RetryFailedPayoutCommandValidator : AbstractValidator<RetryFailedPayoutCommand>
{
    public RetryFailedPayoutCommandValidator()
    {
            RuleFor(v => v.PayoutId).NotEmpty();
    }
}
