using FluentValidation;

namespace Marketplace.Application.Commands;

/// <summary>
/// Validator for PurchaseAppCommand.
/// </summary>
public sealed class PurchaseAppCommandValidator : AbstractValidator<PurchaseAppCommand>
{
    public PurchaseAppCommandValidator()
    {
            RuleFor(v => v.AppListingId).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
    }
}
