using Core.Application.Localization;
using Core.Domain.Enums;
using Entitlements.Application.Commands.Subscriptions.ResumeSubscription;
using Entitlements.Domain.Entities;
using FluentValidation;

namespace Entitlements.Application.Commands.Subscriptions.ResumeSubscription;

/// <summary>
/// Validator for ResumeSubscriptionCommand.
/// </summary>
public sealed class ResumeSubscriptionCommandValidator
    : AbstractValidator<ResumeSubscriptionCommand>
{
    public ResumeSubscriptionCommandValidator()
    {
        RuleFor(v => v.TenantId).NotEmpty();
    }
}
