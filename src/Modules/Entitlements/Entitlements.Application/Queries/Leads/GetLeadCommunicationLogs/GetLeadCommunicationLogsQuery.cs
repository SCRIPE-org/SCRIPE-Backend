using Core.Application.Abstractions;
using Core.Domain.Primitives;
using Entitlements.Application.DTOs.Leads;

namespace Entitlements.Application.Queries.Leads.GetLeadCommunicationLogs;

/// <summary>Query to retrieve all communication logs for a specific platform lead.</summary>
/// <summary>
/// Represents the GetLeadCommunicationLogsQuery type.
/// </summary>
public sealed record GetLeadCommunicationLogsQuery(string LeadId)
    : IQuery<Result<IReadOnlyList<LeadCommunicationLogResponse>>>;
