using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.Leads.BulkUpdateLeadStatus;

/// <summary>
/// Handler for BulkUpdateLeadStatusCommand.
///
/// Processes each lead individually so partial failures (not-found IDs) are
/// gracefully reported in the result summary rather than rolling back the entire batch.
/// All successful updates are committed in a single SaveChangesAsync call.
/// </summary>
public sealed class BulkUpdateLeadStatusCommandHandler
    : IRequestHandler<BulkUpdateLeadStatusCommand, Result<BulkUpdateLeadStatusResult>>
{
    private readonly IPlatformLeadRepository  _leadRepository;
    private readonly ILeadActivityRepository  _activityRepository;
    private readonly IEntitlementsUnitOfWork  _unitOfWork;
    private readonly IIdEncryptionService     _idEncryption;
    private readonly ICurrentUser             _currentUser;

    public BulkUpdateLeadStatusCommandHandler(
        IPlatformLeadRepository leadRepository,
        ILeadActivityRepository activityRepository,
        IEntitlementsUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser)
    {
        _leadRepository    = leadRepository;
        _activityRepository = activityRepository;
        _unitOfWork        = unitOfWork;
        _idEncryption      = idEncryption;
        _currentUser       = currentUser;
    }

    public async Task<Result<BulkUpdateLeadStatusResult>> Handle(
        BulkUpdateLeadStatusCommand request,
        CancellationToken ct)
    {
        if (request.LeadIds.Count == 0)
            return Error.Validation("no_ids", "At least one lead ID is required.");

        if (request.LeadIds.Count > 100)
            return Error.Validation("too_many_ids", "A maximum of 100 leads can be updated in a single bulk operation.");

        int updated  = 0;
        int notFound = 0;
        int skipped  = 0;
        var failedIds = new List<string>();

        var actorAdminId = (_currentUser.IsAuthenticated && _currentUser.Id.HasValue)
            ? _idEncryption.Encrypt(_currentUser.Id.Value)
            : null;
        var actorName = _currentUser.IsAuthenticated ? (_currentUser.Username ?? "Admin") : "System";

        foreach (var encryptedId in request.LeadIds)
        {
            var rawId = _idEncryption.TryDecrypt(encryptedId);
            if (rawId == null)
            {
                failedIds.Add(encryptedId);
                notFound++;
                continue;
            }

            var lead = await _leadRepository.GetByIdAsync(rawId.Value, ct);
            if (lead == null)
            {
                failedIds.Add(encryptedId);
                notFound++;
                continue;
            }

            // Skip leads already in the requested status (idempotent)
            if (lead.Status == request.NewStatus)
            {
                skipped++;
                continue;
            }

            // Skip leads that have already been converted — converting back to Closed would
            // destroy the audit trail. Leads in Converted state are immutable via bulk ops.
            if (lead.Status == LeadStatus.Converted && request.NewStatus != LeadStatus.Converted)
            {
                skipped++;
                continue;
            }

            var previousStatus = lead.Status;
            lead.Status    = request.NewStatus;
            lead.UpdatedAt = DateTime.UtcNow;

            if (!string.IsNullOrWhiteSpace(request.Notes))
                lead.Notes = request.Notes.Trim();

            if (request.NewStatus == LeadStatus.Converted)
                lead.ConvertedAt ??= DateTime.UtcNow;

            // Log activity entry
            var activityType = request.NewStatus == LeadStatus.Closed
                ? LeadActivityType.Closed
                : LeadActivityType.StatusChanged;

            await _activityRepository.AddAsync(new LeadActivity
            {
                LeadId      = rawId.Value,
                Type        = activityType,
                Summary     = $"[Bulk] Status changed from {previousStatus} to {request.NewStatus}",
                Note        = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
                FromStatus  = previousStatus,
                ToStatus    = request.NewStatus,
                ActorAdminId = actorAdminId,
                ActorName   = actorName,
                OccurredAt  = DateTime.UtcNow,
            }, ct);

            await _leadRepository.UpdateAsync(lead, ct);
            updated++;
        }

        // Single transaction for all successful updates
        if (updated > 0)
            await _unitOfWork.SaveChangesAsync(ct);

        return Result<BulkUpdateLeadStatusResult>.Success(
            new BulkUpdateLeadStatusResult(updated, notFound, skipped, failedIds));
    }
}
