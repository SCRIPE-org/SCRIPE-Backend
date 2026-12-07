using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Emails;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Entitlements.Application.Commands.Billing.SendInvoiceEmail;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using static Core.Application.Emails.ScripeEmailTheme;
using Entitlements.Application.Abstractions;

namespace Entitlements.Application.Commands.Billing.SendInvoiceEmail;

/// <summary>
/// Manually sends (or re-sends) an invoice email with PDF attachment.
/// Used from the admin UI "Send Email" action.
/// </summary>
public sealed record SendInvoiceEmailCommand(string InvoiceId, string? OverrideEmail = null)
    : ICommand,
        IIdempotentCommand,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "invoices.manage";
    bool IPlatformEntitlementsRlsRequest.AllowDuringDrillDown => true;

    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
