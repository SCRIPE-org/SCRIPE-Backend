using Compliance.Application.DTOs;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Compliance.Application.Queries.Reports;

/// <summary>
/// Executes read operations to resolve the <see cref="GetComplianceReportById"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetComplianceReportByIdQueryHandler(
    IComplianceReportRepository reportRepo,
    IIdEncryptionService enc,
    ITenantInfoResolver tenantInfoResolver
) : IRequestHandler<GetComplianceReportByIdQuery, Result<ComplianceReportResponse>>
{
    public async Task<Result<ComplianceReportResponse>> Handle(
        GetComplianceReportByIdQuery request,
        CancellationToken ct
    )
    {
        var report = await reportRepo.GetByIdAsync(request.Id, ct);
        if (report is null)
            return Result.Failure<ComplianceReportResponse>(Error.NotFound("Report not found"));

        // Null TenantId (platform-level/global report) resolves to a null TenantName.
        string? tenantName = null;
        if (report.TenantId is { } tenantId)
        {
            var info = await tenantInfoResolver.GetByIdAsync(tenantId, ct);
            tenantName = info?.Name ?? "Unknown";
        }

        return Result.Success(
            new ComplianceReportResponse(
                enc.Encrypt(report.Id),
                report.ReportType,
                report.Title,
                report.RegulationProfile?.Code,
                report.PeriodStart,
                report.PeriodEnd,
                report.FileUrl,
                report.FileSizeBytes,
                report.IsReady,
                report.GeneratedAt,
                tenantName
            )
        );
    }
}
