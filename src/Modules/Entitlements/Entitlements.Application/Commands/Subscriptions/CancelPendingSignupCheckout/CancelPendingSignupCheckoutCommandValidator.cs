using FluentValidation;

namespace Entitlements.Application.Commands.Subscriptions.CancelPendingSignupCheckout;

/// <summary>
/// Validator for CancelPendingSignupCheckoutCommandValidator.
/// </summary>
public sealed class CancelPendingSignupCheckoutCommandValidator : AbstractValidator<CancelPendingSignupCheckoutCommand>
{
    public CancelPendingSignupCheckoutCommandValidator()
    {
        // No validation rules necessary for this internal or saga command
    }
}

