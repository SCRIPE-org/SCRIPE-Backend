using Entitlements.Application.Commands.Subscriptions.AssignEditionSelfService;
using Core.Application.Localization;
using Core.Domain.Enums;
using Entitlements.Domain.Entities;
using FluentValidation;

namespace Entitlements.Application.Commands.Subscriptions.AssignEditionSelfService;

/// <summary>Validates AssignEditionSelfServiceCommand inputs.</summary>
public sealed class AssignEditionSelfServiceCommandValidator
    : AbstractValidator<AssignEditionSelfServiceCommand>
{
    public AssignEditionSelfServiceCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.TenantId)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.tenantId"] }]);

        RuleFor(x => x.EditionId)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.editionId"] }]);

        RuleFor(x => x.Currency)
            .IsInEnum()
            .WithMessage(l["validation.invalidEnum", new { field = l["fields.currency"] }]);

        RuleFor(x => x.PromoCode)
            .MaximumLength(50)
            .WithMessage(l["validation.maxLength", new { field = l["fields.promoCode"], max = 50 }]);
    }
}
