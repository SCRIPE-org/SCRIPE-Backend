using AstraFlow.Mediator;
using Compliance.Domain.Enums;
using Compliance.Domain.Events;
using Compliance.Domain.Interfaces;

namespace Compliance.Application.Commands.Consent;

/// <summary>
/// Executes the business operations for processing the <see cref="RecordConsent"/> command.
/// Integrates with atomic database tracking changes to validate rules, update records, and persist changes.
/// </summary>
public sealed class RecordConsentCommandHandler(
    IConsentRecordRepository consentRecordRepo,
    IConsentSnapshotRepository snapshotRepo,
    IConsentPurposeRepository purposeRepo,
    IComplianceUnitOfWork uow,
    IPublisher publisher
) : IRequestHandler<RecordConsentCommand, Result>
{
    public async Task<Result> Handle(RecordConsentCommand request, CancellationToken ct)
    {
        var purpose = await purposeRepo.GetByIdAsync(request.PurposeId, ct);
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

        // Publish domain event after successful save (webhooks, notifications, analytics)
        // ConsentRecord is Entity<Guid> (not AggregateRoot), so we use IPublisher directly
        if (request.Action == ConsentAction.Granted)
            await publisher.Publish(
                new ConsentGrantedEvent(
                    request.TenantId,
                    request.SubjectId,
                    purpose.Key,
                    request.ConsentVersion
                ),
                ct
            );
        else
            await publisher.Publish(
                new ConsentWithdrawnEvent(request.TenantId, request.SubjectId, purpose.Key),
                ct
            );

        return Result.Success();
    }
}
