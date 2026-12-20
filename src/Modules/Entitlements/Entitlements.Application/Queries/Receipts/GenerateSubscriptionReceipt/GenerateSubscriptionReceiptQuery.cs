using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.DTOs;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Queries.Receipts.GenerateSubscriptionReceipt;

namespace Entitlements.Application.Queries.Receipts.GenerateSubscriptionReceipt;

/// <summary>
/// Generate a professional subscription receipt/invoice PDF for a tenant.
/// </summary>
public sealed record GenerateSubscriptionReceiptQuery(string TenantId)
    : IQuery<Result<ExportResult>>,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "subscriptions.view";
    bool IPlatformEntitlementsRlsRequest.AllowDuringDrillDown => true;
}
