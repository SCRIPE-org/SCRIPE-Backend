using Entitlements.Application.Commands.Billing.SendInvoiceEmail;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Emails;
using Core.Application.Localization;
using AstraFlow.Mediator;

using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using static Core.Application.Emails.ScripeEmailTheme;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.Billing.SendInvoiceEmail;

/// <summary>
/// Manually sends (or re-sends) an invoice email with PDF attachment.
/// Used from the admin UI "Send Email" action.
/// </summary>
public sealed record SendInvoiceEmailCommand(
    string InvoiceId,
    string? OverrideEmail = null
) : ICommand, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
