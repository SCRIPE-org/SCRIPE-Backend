using Entitlements.Application.Commands.Connect.UpdateTenantCommissionRate;
using Core.Application.Localization;
using FluentValidation;

namespace Entitlements.Application.Commands.Connect.UpdateTenantCommissionRate;

/// <summary>
/// Validates UpdateTenantCommissionRateCommand.
/// OWASP: Input validation (A03:2021)
/// PCI DSS: Req 6.5.1 — validate all monetary/rate inputs to prevent manipulation
/// </summary>
public sealed class UpdateTenantCommissionRateCommandValidator : AbstractValidator<UpdateTenantCommissionRateCommand>
{
    public UpdateTenantCommissionRateCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.TenantId)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.tenantId"] }]);

        RuleFor(x => x.Rate)
            .InclusiveBetween(0m, 1m)
            .When(x => x.Rate.HasValue)
            .WithMessage("Commission rate must be between 0% (0.00) and 100% (1.00).");
    }
}
