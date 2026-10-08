using Core.Application.Localization;
using Core.Domain.Enums;
using Entitlements.Application.Commands.Subscriptions.ChangeEdition;
using Entitlements.Domain.Entities;
using FluentValidation;

namespace Entitlements.Application.Commands.Subscriptions.ChangeEdition;

/// <summary>
/// Validator for ChangeEditionCommand.
/// </summary>
public sealed class ChangeEditionCommandValidator : AbstractValidator<ChangeEditionCommand>
{
    public ChangeEditionCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.NewEditionId).NotEmpty();
            RuleFor(v => v.PromoCode).MaximumLength(200).When(v => v.PromoCode != null);
    }
}
