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
        var limit = await featureChecker.GetLimitAsync(
            request.TenantId,
            "Compliance.Dsr.MaxActivePerTenant",
            ct
        );
        if (limit >= 0)
        {
            var activeCount = await dsrRepo.CountAsync(x => x.TenantId == request.TenantId 
                && x.Status != DsrStatus.Completed 
                && x.Status != DsrStatus.Rejected 
                && x.Status != DsrStatus.Cancelled, ct);
            if (activeCount >= limit)
            {
                return Error.Validation(
                    ErrorCodes.QuotaExceeded,
                    $"Maximum active DSR requests limit reached ({limit})."
                );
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
