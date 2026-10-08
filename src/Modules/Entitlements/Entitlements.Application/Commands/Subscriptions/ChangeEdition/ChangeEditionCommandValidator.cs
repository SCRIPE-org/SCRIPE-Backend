using Entitlements.Application.Commands.Subscriptions.ChangeEdition;
using Core.Application.Localization;
using Core.Domain.Enums;
using Entitlements.Domain.Entities;
using FluentValidation;

namespace Entitlements.Application.Commands.Subscriptions.ChangeEdition;

/// <summary>Validates ChangeEditionCommand inputs.</summary>
/// <summary>
/// Represents the ChangeEditionCommandValidator type.
/// </summary>
public sealed class ChangeEditionCommandValidator : AbstractValidator<ChangeEditionCommand>
{
    public ChangeEditionCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.TenantId)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.tenantId"] }]);

        RuleFor(x => x.NewEditionId)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.editionId"] }]);

        RuleFor(x => x.NewType)
            .IsInEnum()
            .WithMessage(l["validation.invalidEnum", new { field = l["fields.subscriptionType"] }]);

        RuleFor(x => x.ExpiryBehavior)
            .IsInEnum()
            .WithMessage(l["validation.invalidEnum", new { field = l["fields.expiryBehavior"] }]);

        RuleFor(x => x.PromoCode)
            .MaximumLength(50)
            .WithMessage(l["validation.maxLength", new { field = l["fields.promoCode"], max = 50 }]);
    }
}
