using Entitlements.Application.Commands.Subscriptions.AssignEdition;
using Core.Application.Localization;
using Core.Domain.Enums;
using Entitlements.Domain.Entities;
using FluentValidation;

namespace Entitlements.Application.Commands.Subscriptions.AssignEdition;

/// <summary>Validates AssignEditionCommand inputs.</summary>
/// <summary>
/// Represents the AssignEditionCommandValidator type.
/// </summary>
public sealed class AssignEditionCommandValidator : AbstractValidator<AssignEditionCommand>
{
    public AssignEditionCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.TenantId)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.tenantId"] }]);

        RuleFor(x => x.EditionId)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.editionId"] }]);

        RuleFor(x => x.Type)
            .IsInEnum()
            .WithMessage(l["validation.invalidEnum", new { field = l["fields.subscriptionType"] }]);

        RuleFor(x => x.ExpiryBehavior)
            .IsInEnum()
            .WithMessage(l["validation.invalidEnum", new { field = l["fields.expiryBehavior"] }]);

        RuleFor(x => x.Currency)
            .IsInEnum()
            .WithMessage(l["validation.invalidEnum", new { field = l["fields.currency"] }]);

        RuleFor(x => x.PromoCode)
            .MaximumLength(50)
            .WithMessage(l["validation.maxLength", new { field = l["fields.promoCode"], max = 50 }]);

        RuleFor(x => x.EndDate)
            .GreaterThan(DateTime.UtcNow)
            .When(x => x.EndDate.HasValue)
            .WithMessage(l["validation.futureDate", new { field = l["fields.endDate"] }]);
    }
}
