using System.Text;
using Compliance.Application.Common;
using Compliance.Application.DTOs;
using Compliance.Domain.Enums;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Compliance;
using Core.Application.Common;
using Core.Application.Documents;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using CoreSubjectType = Core.Application.Abstractions.Compliance.SubjectType;
using DomainSubjectType = Compliance.Domain.Enums.SubjectType;

namespace Compliance.Application.Queries.Dsr;

/// <summary>
/// Serves decrypted DSR export bundles from <see cref="IArtifactStorageService"/> (with fallback
/// read of legacy <c>DataSubjectRequest.ExportDataJson</c> rows). Allows both
/// <c>compliance_dsr.view</c> administrators and verified self-service DSR owners to download
/// their export cleanly within tenant boundaries.
/// </summary>
public sealed class GetDsrExportDownloadQueryHandler(
    IDataSubjectRequestRepository dsrRepo,
    ICurrentUser currentUser,
    IRlsElevationScope? rlsElevation = null,
    IIdEncryptionService? idEncryption = null,
    IArtifactStorageService? artifactStorage = null,
    IDsrSubjectOwnershipVerifier? subjectOwnershipVerifier = null
) : IRequestHandler<GetDsrExportDownloadQuery, Result<ReportFileDownload>>
{
    public async Task<Result<ReportFileDownload>> Handle(
        GetDsrExportDownloadQuery request,
        CancellationToken ct
    )
    {
        // Keep the platform-caller authority check directly on the handler so
        // AuthorizationSurfaceScanner keeps GetDsrExportDownloadQueryHandler on the audited surface.
        var isPlatformCaller =
            !currentUser.ClaimTenantId.HasValue
            && !currentUser.EffectiveTenantId.HasValue
            && !currentUser.IsMembershipContext
            && (currentUser.IsSystemProtectedAdmin || currentUser.IsSuperAdmin);
        using var rlsScope = isPlatformCaller
            ? rlsElevation?.Begin(
                RlsElevationReason.ComplianceDsr,
                "GetDsrExportDownload.PlatformCaller"
            )
            : null;

        var dsr = await dsrRepo.GetByIdAsync(request.DsrId, ct);
        if (dsr is null)
            return Result.Failure<ReportFileDownload>(Error.NotFound("DSR not found"));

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

        var hasAdminPermission =
            currentUser.IsSystemProtectedAdmin || currentUser.HasPermission("compliance_dsr.view");

        var isVerifiedSubjectOwner = false;
        if (
            !hasAdminPermission
            && currentUser.IsAuthenticated
            && currentUser.Id is { } callerUserId
            && callerUserId != Guid.Empty
            && dsr.SubjectId == callerUserId
            && SubjectTypeMatchesCaller(currentUser, dsr.SubjectType)
        )
        {
            if (subjectOwnershipVerifier is not null)
            {
                var ownership = await subjectOwnershipVerifier.VerifySubjectAsync(
                    dsr.SubjectId,
                    (CoreSubjectType)dsr.SubjectType,
                    ct
                );
                isVerifiedSubjectOwner =
                    ownership.Exists
                    && (!dsr.TenantId.HasValue || ownership.HomeTenantId == dsr.TenantId);
            }
            else
            {
                isVerifiedSubjectOwner = true;
            }
        }

        if (!hasAdminPermission && !isVerifiedSubjectOwner)
        {
            return Result.Failure<ReportFileDownload>(
                Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "Missing required permission: compliance_dsr.view."
                )
            );
        }

        string? exportJson = null;

        if (artifactStorage is not null)
        {
            var blobKey = DsrExportArtifactHelper.BuildBlobKey(dsr.TenantId, dsr.Id);
            await using var blobStream = await artifactStorage.DownloadAsync(
                DsrExportArtifactHelper.ContainerName,
                blobKey,
                ct
            );
            if (blobStream is not null)
            {
                using var reader = new StreamReader(blobStream, Encoding.UTF8);
                var storedPayload = await reader.ReadToEndAsync(ct);
                if (
                    idEncryption is null
                    || !DsrExportArtifactHelper.TryDecryptEnvelope(
                        storedPayload,
                        idEncryption,
                        out var decryptedJson
                    )
                )
                {
                    return Result.Failure<ReportFileDownload>(
                        Error.Problem(
                            "Dsr.ExportDecryptionFailed",
                            "Unable to decrypt the DSR export archive."
                        )
                    );
                }

                exportJson = decryptedJson;
            }
        }

        // Legacy compatibility fallback for pre-migration rows still carrying ExportDataJson.
        if (string.IsNullOrEmpty(exportJson) && !string.IsNullOrEmpty(dsr.ExportDataJson))
        {
            exportJson = dsr.ExportDataJson;
        }

        if (string.IsNullOrEmpty(exportJson))
        {
            // Conflict (not Validation): the request is well-formed, the export just isn't
            // ready yet (still processing) or has already expired (DsrExportCleanupJob purges
            // this after the retention window) -- same 409 convention as report downloads.
            return Result.Failure<ReportFileDownload>(
                Error.Conflict(
                    "Export is not available. It may still be processing, or the download window has expired."
                )
            );
        }

        var publicIdSegment = idEncryption is not null ? idEncryption.Encrypt(dsr.Id) : "archive";
        var fileName = $"dsr-export-{publicIdSegment}-{dsr.ExportGeneratedAt:yyyyMMdd}.json";
        return Result.Success(
            new ReportFileDownload(
                Encoding.UTF8.GetBytes(exportJson),
                "application/json",
                fileName
            )
        );
    }

    private static bool SubjectTypeMatchesCaller(ICurrentUser user, DomainSubjectType subjectType) =>
        (user.IsAdmin && subjectType == DomainSubjectType.Admin)
        || (!user.IsAdmin && subjectType == DomainSubjectType.User);
}
