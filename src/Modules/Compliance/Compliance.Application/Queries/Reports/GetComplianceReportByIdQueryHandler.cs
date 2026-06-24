using Compliance.Application.DTOs;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;

using Core.Application.Common;
namespace Compliance.Application.Queries.Reports;

/// <summary>
/// Handles the execution of the <see cref="GetComplianceReportById"/> query.
/// </summary>
public sealed class GetComplianceReportByIdQueryHandler(
    IComplianceReportRepository reportRepo,
    IIdEncryptionService enc
) : IRequestHandler<GetComplianceReportByIdQuery, Result<ComplianceReportResponse>>
{
    public async Task<Result<ComplianceReportResponse>> Handle(
        GetComplianceReportByIdQuery request, CancellationToken ct)
    {
        var report = await reportRepo.GetByIdAsync(request.Id, ct);
        if (report is null)
            return Result.Failure<ComplianceReportResponse>(Error.NotFound("Report not found"));

        return Result.Success(new ComplianceReportResponse(
            enc.Encrypt(report.Id),
            report.ReportType,
            report.Title,
            report.RegulationProfile?.Code,
            report.PeriodStart,
            report.PeriodEnd,
            report.FileUrl,
            report.FileSizeBytes,
            report.IsReady,
            report.GeneratedAt
        ));
    }
}
