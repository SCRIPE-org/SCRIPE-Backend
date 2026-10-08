using Core.Application.Localization;
using Entitlements.Application.Commands.Billing.CreatePaymentLink;
using FluentValidation;

namespace Entitlements.Application.Commands.Billing.CreatePaymentLink;

/// <summary>
/// Validator for CreatePaymentLinkCommand.
/// </summary>
public sealed class CreatePaymentLinkCommandValidator : AbstractValidator<CreatePaymentLinkCommand>
{
    public CreatePaymentLinkCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.EditionId).NotEmpty();
            RuleFor(v => v.SubscriptionType).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Currency).MaximumLength(200).When(v => v.Currency != null);
    }
}
