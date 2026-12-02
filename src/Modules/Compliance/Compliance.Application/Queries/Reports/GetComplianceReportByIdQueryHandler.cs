using Compliance.Application.DTOs;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;

namespace Compliance.Application.Queries.Reports;

/// <summary>
/// Executes read operations to resolve the <see cref="GetComplianceReportById"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetComplianceReportByIdQueryHandler(
    IComplianceReportRepository reportRepo,
    IIdEncryptionService enc,
    ITenantInfoResolver tenantInfoResolver,
    ICurrentUser? currentUser = null,
    IPermissionChecker? permissionChecker = null
) : IRequestHandler<GetComplianceReportByIdQuery, Result<ComplianceReportResponse>>
{
    public async Task<Result<ComplianceReportResponse>> Handle(
        GetComplianceReportByIdQuery request,
        CancellationToken ct
    )
    {
        if (currentUser is null || !currentUser.IsAuthenticated)
            return Result.Failure<ComplianceReportResponse>(
                Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication is required.")
            );

        if (
            !currentUser.IsSystemProtectedAdmin
            && !currentUser.HasPermission("compliance_reports.view")
        )
        {
            return Result.Failure<ComplianceReportResponse>(
                Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "Missing required permission: compliance_reports.view."
                )
            );
        }

        var report = await reportRepo.GetByIdAsync(request.Id, ct);
        if (report is null)
            return Result.Failure<ComplianceReportResponse>(Error.NotFound("Report not found"));

        var isPlatformCaller =
            !currentUser.ClaimTenantId.HasValue
            && !currentUser.EffectiveTenantId.HasValue
            && !currentUser.IsMembershipContext
            && (currentUser.IsSystemProtectedAdmin || currentUser.IsSuperAdmin);

        if (report.TenantId is null)
        {
            if (!isPlatformCaller)
            {
                return Result.Failure<ComplianceReportResponse>(
                    Error.Forbidden(
                        ErrorCodes.Forbidden,
                        "Platform-wide compliance reports are restricted to platform administrators."
                    )
                );
            }
        }
        else
        {
            var reportTenantId = report.TenantId.Value;
            if (!isPlatformCaller)
            {
                var callerTenantId =
                    currentUser.EffectiveTenantId
                    ?? currentUser.ClaimTenantId
                    ?? currentUser.TenantId
                    ?? Guid.Empty;
                if (callerTenantId != reportTenantId)
                {
                    return Result.Failure<ComplianceReportResponse>(
                        Error.Forbidden(
                            ErrorCodes.Forbidden,
                            "You do not have access to this tenant's compliance report."
                        )
                    );
                }
            }

            if (
                permissionChecker is not null
                && !await permissionChecker.CanAccessTenantAsync(reportTenantId, ct)
            )
            {
                return Result.Failure<ComplianceReportResponse>(
                    Error.Forbidden(
                        ErrorCodes.Forbidden,
                        "You do not have access to this tenant's compliance report."
                    )
                );
            }
        }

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
