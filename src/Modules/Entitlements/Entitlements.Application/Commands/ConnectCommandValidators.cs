using Core.Application.Localization;
using FluentValidation;

namespace Entitlements.Application.Commands;

// ═══════════════════════════════════════════════════════════════
// STRIPE CONNECT COMMAND VALIDATORS
// FluentValidation: runs via the NEXORA mediator ValidationBehavior pipeline.
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Validates CreateConnectAccountCommand.
/// OWASP: Input validation (A03:2021)
/// ASVS: V5.1 Input Validation Requirements
/// </summary>
public sealed class CreateConnectAccountCommandValidator : AbstractValidator<CreateConnectAccountCommand>
{
    public CreateConnectAccountCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.TenantId)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.tenantId"] }]);
    }
}

/// <summary>
/// Validates RefreshOnboardingLinkCommand.
/// OWASP: Input validation (A03:2021)
/// </summary>
public sealed class RefreshOnboardingLinkCommandValidator : AbstractValidator<RefreshOnboardingLinkCommand>
{
    public RefreshOnboardingLinkCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.TenantId)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.tenantId"] }]);
    }
}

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

/// <summary>
/// Validates ProcessConnectWebhookCommand.
/// OWASP: Input validation for webhook payload (A03:2021)
/// ASVS: V13.2 RESTful Web Service Verification
/// </summary>
public sealed class ProcessConnectWebhookCommandValidator : AbstractValidator<ProcessConnectWebhookCommand>
{
    public ProcessConnectWebhookCommandValidator()
    {
        RuleFor(x => x.StripeEventJson)
            .NotEmpty()
            .WithMessage("Webhook payload is required.")
            .MaximumLength(1_000_000) // 1MB max — prevent DoS via oversized payloads
            .WithMessage("Webhook payload exceeds maximum size.");

        RuleFor(x => x.StripeSignature)
            .NotEmpty()
            .WithMessage("Stripe-Signature header is required.")
            .MaximumLength(500) // Stripe signatures are ~200 chars
            .WithMessage("Stripe-Signature exceeds expected length.");
    }
}

/// <summary>
/// Validates UpdateGlobalCommissionRateCommand.
/// PCI DSS: Req 6.5.1 — strict bounds on monetary configuration
/// </summary>
public sealed class UpdateGlobalCommissionRateCommandValidator : AbstractValidator<UpdateGlobalCommissionRateCommand>
{
    public UpdateGlobalCommissionRateCommandValidator()
    {
        RuleFor(x => x.Rate)
            .InclusiveBetween(0m, 0.50m) // Cap global rate at 50% — safety guard
            .WithMessage("Global commission rate must be between 0% and 50%.");
    }
}
