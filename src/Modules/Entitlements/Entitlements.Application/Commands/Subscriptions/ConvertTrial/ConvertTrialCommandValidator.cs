using Entitlements.Application.Commands.Subscriptions.ConvertTrial;
using Core.Application.Localization;
using Core.Domain.Enums;
using Entitlements.Domain.Entities;
using FluentValidation;

namespace Entitlements.Application.Commands.Subscriptions.ConvertTrial;

/// <summary>Validates ConvertTrialCommand inputs.</summary>
/// <summary>
/// Represents the ConvertTrialCommandValidator type.
/// </summary>
public sealed class ConvertTrialCommandValidator : AbstractValidator<ConvertTrialCommand>
{
    public ConvertTrialCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.TenantId)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.tenantId"] }]);

        RuleFor(x => x.NewType)
            .IsInEnum()
            .WithMessage(l["validation.invalidEnum", new { field = l["fields.subscriptionType"] }])
            .Must(t => t != SubscriptionType.Trial)
            .WithMessage(l["subscription.cannotConvertToTrial"]);
    }
}
