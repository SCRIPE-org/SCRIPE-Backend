using System.Text;
using Compliance.Application.DTOs;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Compliance.Application.Queries.Dsr;

/// <summary>
/// Serves the export payload DsrExecutionJob assembled and persisted to
/// DataSubjectRequest.ExportDataJson. Controller responsibility: send query,
/// return File(result) -- no format/ownership logic belongs in the controller.
/// </summary>
public sealed class GetDsrExportDownloadQueryHandler(
    IDataSubjectRequestRepository dsrRepo,
    ICurrentUser currentUser
) : IRequestHandler<GetDsrExportDownloadQuery, Result<ReportFileDownload>>
{
    public async Task<Result<ReportFileDownload>> Handle(
        GetDsrExportDownloadQuery request,
        CancellationToken ct
    )
    {
        var dsr = await dsrRepo.GetByIdAsync(request.DsrId, ct);
        if (dsr is null)
            return Result.Failure<ReportFileDownload>(Error.NotFound("DSR not found"));

        // request.TenantId collapses to null both for a true super admin AND for an ordinary
        // null-tenant admin (see ComplianceDsrController's `IsSuperAdmin ? null : TenantId`), so
        // the null branch has to re-check the caller directly rather than trust that collapse.
        var isPlatformCaller =
            !currentUser.ClaimTenantId.HasValue
            && !currentUser.EffectiveTenantId.HasValue
            && !currentUser.IsMembershipContext
            && (currentUser.IsSystemProtectedAdmin || currentUser.IsSuperAdmin);

        if (request.TenantId.HasValue)
        {
            var callerTenantId = currentUser.EffectiveTenantId
                ?? currentUser.ClaimTenantId
                ?? currentUser.TenantId;
            if (
                !isPlatformCaller
                && (!callerTenantId.HasValue || callerTenantId.Value != request.TenantId.Value)
            )
            {
                return Result.Failure<ReportFileDownload>(Error.NotFound("DSR not found"));
            }

            if (dsr.TenantId != request.TenantId.Value)
                return Result.Failure<ReportFileDownload>(Error.NotFound("DSR not found"));
        }
        else if (!isPlatformCaller)
        {
            return Result.Failure<ReportFileDownload>(Error.NotFound("DSR not found"));
        }

        if (string.IsNullOrEmpty(dsr.ExportDataJson))
            // Conflict (not Validation): the request is well-formed, the export just isn't
            // ready yet (still processing) or has already expired (DsrExportCleanupJob nulls
            // this after the retention window) -- same 409 convention as report downloads.
            return Result.Failure<ReportFileDownload>(
                Error.Conflict(
                    "Export is not available. It may still be processing, or the download window has expired."
                )
            );

        var fileName = $"dsr-export-{dsr.Id}-{dsr.ExportGeneratedAt:yyyyMMdd}.json";
        return Result.Success(
            new ReportFileDownload(
                Encoding.UTF8.GetBytes(dsr.ExportDataJson),
                "application/json",
                fileName
            )
        );
    }
}
