using Core.Application.Localization;
using Core.Domain.Enums;
using Entitlements.Application.Commands.Subscriptions.AssignEditionSelfService;
using Entitlements.Domain.Entities;
using FluentValidation;

namespace Entitlements.Application.Commands.Subscriptions.AssignEditionSelfService;

/// <summary>
/// Validator for AssignEditionSelfServiceCommand.
/// </summary>
public sealed class AssignEditionSelfServiceCommandValidator : AbstractValidator<AssignEditionSelfServiceCommand>
{
    public AssignEditionSelfServiceCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.EditionId).NotEmpty();
            RuleFor(v => v.BillingCycle).MaximumLength(200).When(v => v.BillingCycle != null);
            RuleFor(v => v.CheckoutMode).MaximumLength(200).When(v => v.CheckoutMode != null);
            RuleFor(v => v.CustomerEmail).MaximumLength(200).When(v => v.CustomerEmail != null);
    }
}
