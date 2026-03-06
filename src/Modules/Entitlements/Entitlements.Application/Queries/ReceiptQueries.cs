using Core.Application.DTOs;
using Core.Application.Messaging;

namespace Entitlements.Application.Queries;

/// <summary>
/// Generate a professional subscription receipt/invoice PDF for a tenant.
/// </summary>
public sealed record GenerateSubscriptionReceiptQuery(string TenantId) : IQuery<ExportResult>;
