using Compliance.Domain.Entities;
using Compliance.Domain.Enums;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Compliance;
using Core.Application.Common;
using Core.Application.Localization;
using CoreSubjectType = Core.Application.Abstractions.Compliance.SubjectType;

namespace Compliance.Application.Commands.Dsr;

/// <summary>
/// Executes the business operations for processing the <see cref="SubmitDsr"/> command.
/// Enforces tenant quota limits, cross-tenant subject ownership verification, and
/// protected-administrator safeguards before persisting a Data Subject Request.
/// </summary>
public sealed class SubmitDsrCommandHandler(
    IDataSubjectRequestRepository dsrRepo,
    IRegulationProfileRepository regulationRepo,
    IComplianceUnitOfWork uow,
    IIdEncryptionService enc,
    IFeatureChecker featureChecker,
    IDsrSubjectOwnershipVerifier subjectOwnershipVerifier
) : IRequestHandler<SubmitDsrCommand, Result<string>>
{
    public async Task<Result<string>> Handle(SubmitDsrCommand request, CancellationToken ct)
    {
        if (request.TenantId == Guid.Empty)
        {
            return Result.Failure<string>(
                Error.Forbidden(ErrorCodes.Forbidden, "Tenant context is required to submit a DSR.")
            );
        }

        if (request.SubjectId == Guid.Empty)
        {
            return Result.Failure<string>(
                Error.Validation(ErrorCodes.InvalidId, "A valid data subject ID is required.")
            );
        }

        var ownership = await subjectOwnershipVerifier.VerifySubjectAsync(
            request.SubjectId,
            (CoreSubjectType)request.SubjectType,
            ct
        );

        if (!ownership.Exists)
        {
            return Result.Failure<string>(Error.NotFound("Data subject not found."));
        }

        if (request.TenantId is { } scopedTenantId && ownership.HomeTenantId != scopedTenantId)
        {
            return Result.Failure<string>(Error.NotFound("Data subject not found."));
        }

        if (
            ownership.IsProtectedAdmin
            && request.RequestType is DsrRequestType.Erasure or DsrRequestType.Restriction
        )
        {
            return Result.Failure<string>(
                Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "Protected administrators cannot be erased or restricted via DSR."
                )
            );
        }

        // Per-tenant quota only applies when there IS a tenant: a genuine platform-level caller
        // (TenantId == null) submits a global DSR and is not subject to per-tenant quotas.
        if (request.TenantId is { } tenantId)
        {
            var limit = await featureChecker.GetLimitAsync(
                tenantId,
                "Compliance.Dsr.MaxActivePerTenant",
                ct
            );
            if (limit >= 0)
            {
                var activeCount = await dsrRepo.CountAsync(
                    x =>
                        x.TenantId == tenantId
                        && x.Status != DsrStatus.Completed
                        && x.Status != DsrStatus.Rejected
                        && x.Status != DsrStatus.Cancelled,
                    ct
                );
                if (activeCount >= limit)
                {
                    return Error.Validation(
                        ErrorCodes.QuotaExceeded,
                        $"Maximum active DSR requests limit reached ({limit})."
                    );
                }
            }
        }

        var regulation = await regulationRepo.GetByCodeAsync(request.RegulationCode, ct);
        if (regulation is null)
            return Result.Failure<string>(Error.NotFound("Regulation profile not found"));

        var dsr = new DataSubjectRequest
        {
            Id = Guid.NewGuid(),
            TenantId = request.TenantId,
            SubjectType = request.SubjectType,
            SubjectId = request.SubjectId,
            SubjectEmail = request.SubjectEmail,
            RequestType = request.RequestType,
            RegulationProfileId = regulation.Id,
            Status = DsrStatus.Pending,
            Deadline = DateTime.UtcNow.AddDays(regulation.DsrDeadlineDays),
            RequesterNotes = request.RequesterNotes,
        };

        var history = new DsrStatusHistory
        {
            Id = Guid.NewGuid(),
            DataSubjectRequestId = dsr.Id,
            TenantId = dsr.TenantId,
            FromStatus = DsrStatus.Pending,
            ToStatus = DsrStatus.Pending,
            Notes = "DSR submitted",
            OccurredAt = DateTime.UtcNow,
        };

        dsr.StatusHistory.Add(history);
        await dsrRepo.AddAsync(dsr, ct);
        await uow.SaveChangesAsync(ct);

        return Result.Success<string>(enc.Encrypt(dsr.Id));
    }
}
