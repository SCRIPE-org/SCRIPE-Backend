using FluentValidation;

namespace Marketplace.Application.Commands;

/// <summary>
/// Validator for ProcessPayoutCommand.
/// </summary>
public sealed class ProcessPayoutCommandValidator : AbstractValidator<ProcessPayoutCommand>
{
    public ProcessPayoutCommandValidator()
    {
            RuleFor(v => v.PayoutId).NotEmpty();
    }
}
