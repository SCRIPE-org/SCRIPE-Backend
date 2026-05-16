using Core.Application.DTOs;
using AstraFlow.Mediator;

using Core.Application.Common;
namespace Entitlements.Application.Queries;

/// <summary>
/// Generate a professional subscription receipt/invoice PDF for a tenant.
/// </summary>
public sealed record GenerateSubscriptionReceiptQuery(string TenantId) : IRequest<Result<ExportResult>>;
