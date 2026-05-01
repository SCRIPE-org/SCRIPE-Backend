using Compliance.Application.DTOs;
using Compliance.Domain.Enums;
using Compliance.Domain.Events;
using Compliance.Domain.Interfaces;

namespace Compliance.Application.Commands.Consent;

// ── Record Consent ────────────────────────────────────────────────────────────

public record RecordConsentCommand(
    Guid TenantId,
    SubjectType SubjectType,
    Guid SubjectId,
    string PurposeId,
    ConsentAction Action,
    string ConsentVersion,
    string? IpAddress,
    string? UserAgent,
    string CollectionMethod
) : ICommand;

public class RecordConsentCommandHandler(
    IConsentRecordRepository consentRecordRepo,
    IConsentSnapshotRepository snapshotRepo,
    IConsentPurposeRepository purposeRepo,
    IComplianceUnitOfWork uow
) : ICommandHandler<RecordConsentCommand>
{
    public async Task<Result> Handle(RecordConsentCommand request, CancellationToken ct)
    {
        var purpose = await purposeRepo.GetByIdAsync(Guid.Parse(request.PurposeId), ct);
        if (purpose is null)
            return Result.Failure(Error.NotFound("Consent purpose not found"));

        // Append-only: always insert a new ledger record
        var record = new Domain.Entities.ConsentRecord
        {
            Id = Guid.NewGuid(),
            TenantId = request.TenantId,
            SubjectType = request.SubjectType,
            SubjectId = request.SubjectId,
            PurposeId = purpose.Id,
            Action = request.Action,
            ConsentVersion = request.ConsentVersion,
            IpAddress = request.IpAddress,
            UserAgent = request.UserAgent,
            RegulationBasis = purpose.LegalBasis,
            CollectionMethod = request.CollectionMethod,
            RecordedAt = DateTime.UtcNow,
        };

        await consentRecordRepo.AddAsync(record, ct);

        // Upsert snapshot for fast current-state queries
        var snapshot = new Domain.Entities.ConsentSnapshot
        {
            Id = Guid.NewGuid(),
            TenantId = request.TenantId,
            SubjectType = request.SubjectType,
            SubjectId = request.SubjectId,
            PurposeId = purpose.Id,
            CurrentAction = request.Action,
            ConsentVersion = request.ConsentVersion,
            LastUpdatedAt = DateTime.UtcNow,
            RequiresReConsent = false,
        };

        await snapshotRepo.UpsertAsync(snapshot, ct);
        await uow.SaveChangesAsync(ct);

        // Events dispatched by outbox pattern post-save
        _ = request.Action == ConsentAction.Granted
            ? (object)new ConsentGrantedEvent(request.TenantId, request.SubjectId, purpose.Key, request.ConsentVersion)
            : new ConsentWithdrawnEvent(request.TenantId, request.SubjectId, purpose.Key);

        return Result.Success();
    }
}
