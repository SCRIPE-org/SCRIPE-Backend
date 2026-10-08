using Core.Application.Localization;
using Core.Domain.Enums;
using Entitlements.Application.Commands.Subscriptions.AssignEdition;
using Entitlements.Domain.Entities;
using FluentValidation;

namespace Entitlements.Application.Commands.Subscriptions.AssignEdition;

/// <summary>
/// Validator for AssignEditionCommand.
/// </summary>
public sealed class AssignEditionCommandValidator : AbstractValidator<AssignEditionCommand>
{
    public AssignEditionCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.EditionId).NotEmpty();
            RuleFor(v => v.PromoCode).MaximumLength(200).When(v => v.PromoCode != null);
    }
}
