using Compliance.Infrastructure.Persistence;
using Core.Application.Abstractions.Compliance;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Compliance.Infrastructure.Providers;

/// <summary>
/// Exports Compliance module PII data for DSR export requests.
/// Covers: Data Subject Requests history, Consent ledger, and Consent snapshots.
/// </summary>
public class ComplianceUserDataProvider(
    ComplianceDbContext context,
    ILogger<ComplianceUserDataProvider> logger
) : IUserDataProvider
{
    private readonly ILogger<ComplianceUserDataProvider> _logger = logger;
    public string ModuleName => "Compliance";

    public async Task<UserDataExportSection> ExportUserDataAsync(
        Guid subjectId,
        SubjectType subjectType,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        var data = new Dictionary<string, object?>();
        var domainSubjectType = (global::Compliance.Domain.Enums.SubjectType)subjectType;

        var dsrs = await context
            .DataSubjectRequests.AsNoTracking()
            .IgnoreQueryFilters()
            .Where(d =>
                d.SubjectId == subjectId
                && d.SubjectType == domainSubjectType
                && (!tenantId.HasValue || d.TenantId == tenantId.Value)
            )
            .Select(d => new
            {
                d.Id,
                d.RequestType,
                d.Status,
                d.CreatedAt,
                d.CompletedAt,
                d.RequesterNotes,
                d.SubjectEmail,
            })
            .ToListAsync(ct);

        if (dsrs.Count > 0)
        {
            data["dataSubjectRequests"] = dsrs;
        }

        var consentRecords = await context
            .ConsentRecords.AsNoTracking()
            .IgnoreQueryFilters()
            .Include(c => c.Purpose)
            .Where(c =>
                c.SubjectId == subjectId
                && c.SubjectType == domainSubjectType
                && (!tenantId.HasValue || c.TenantId == tenantId.Value)
            )
            .Select(c => new
            {
                c.Id,
                Purpose = c.Purpose.Name,
                c.Action,
                c.ConsentVersion,
                c.IpAddress,
                c.UserAgent,
                c.RegulationBasis,
                c.CollectionMethod,
                c.RecordedAt,
            })
            .ToListAsync(ct);

        if (consentRecords.Count > 0)
        {
            data["consentRecords"] = consentRecords;
        }

        var consentSnapshots = await context
            .ConsentSnapshots.AsNoTracking()
            .IgnoreQueryFilters()
            .Include(c => c.Purpose)
            .Where(c =>
                c.SubjectId == subjectId
                && c.SubjectType == domainSubjectType
                && (!tenantId.HasValue || c.TenantId == tenantId.Value)
            )
            .Select(c => new
            {
                Purpose = c.Purpose.Name,
                HasConsent = c.CurrentAction
                    == global::Compliance.Domain.Enums.ConsentAction.Granted,
                c.LastUpdatedAt,
                c.RequiresReConsent,
            })
            .ToListAsync(ct);

        if (consentSnapshots.Count > 0)
        {
            data["activeConsents"] = consentSnapshots;
        }

        return new UserDataExportSection(ModuleName, data);
    }
}
