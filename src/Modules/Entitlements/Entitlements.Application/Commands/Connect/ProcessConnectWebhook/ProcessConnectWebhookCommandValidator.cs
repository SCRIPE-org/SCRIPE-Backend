using Entitlements.Application.Commands.Connect.ProcessConnectWebhook;
using Core.Application.Localization;
using FluentValidation;

namespace Entitlements.Application.Commands.Connect.ProcessConnectWebhook;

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
