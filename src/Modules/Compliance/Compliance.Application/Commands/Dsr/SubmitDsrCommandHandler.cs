using Compliance.Domain.Entities;
using Compliance.Domain.Enums;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;

namespace Compliance.Application.Commands.Dsr;

/// <summary>
/// Executes the business operations for processing the <see cref="SubmitDsr"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks to validate rules, update records, and persist changes.
/// </summary>
public sealed class SubmitDsrCommandHandler(
    IDataSubjectRequestRepository dsrRepo,
    IRegulationProfileRepository regulationRepo,
    IComplianceUnitOfWork uow,
    IIdEncryptionService enc,
    IFeatureChecker featureChecker
) : IRequestHandler<SubmitDsrCommand, Result<string>>
{
    public async Task<Result<string>> Handle(SubmitDsrCommand request, CancellationToken ct)
    {
        // Per-tenant quota only applies when there IS a tenant: a platform/system principal (no
        // TenantId -- only reachable here as a genuine platform-level caller, since the
        // feature-check pipeline behavior rejects any other no-tenant caller) is submitting a
        // GLOBAL DSR, not consuming any one tenant's quota, so Compliance.Dsr.MaxActivePerTenant
        // doesn't apply to it at all -- mirrors CreateRetentionPolicyCommandHandler. Previously
        // this coalesced the no-tenant case to a fake Guid.Empty "tenant" at the controller
        // boundary and checked the quota against THAT, so every no-tenant caller platform-wide
        // shared one fake quota bucket -- and with the default limit of 0, every global DSR
        // submission was rejected outright.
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
