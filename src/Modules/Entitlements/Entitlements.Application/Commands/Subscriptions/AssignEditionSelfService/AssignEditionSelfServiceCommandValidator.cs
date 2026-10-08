using Entitlements.Application.Commands.Subscriptions.AssignEditionSelfService;
using Core.Application.Localization;
using Core.Domain.Enums;
using Entitlements.Domain.Entities;
using FluentValidation;

namespace Entitlements.Application.Commands.Subscriptions.AssignEditionSelfService;

/// <summary>Validates AssignEditionSelfServiceCommand inputs.</summary>
/// <summary>
/// Represents the AssignEditionSelfServiceCommandValidator type.
/// </summary>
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
    }
}
