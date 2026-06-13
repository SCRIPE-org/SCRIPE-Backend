using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.Leads.UpdateLeadStatus;

/// <summary>Handler for UpdateLeadStatusByEncryptedIdCommand.</summary>
public sealed class UpdateLeadStatusByEncryptedIdCommandHandler
    : IRequestHandler<UpdateLeadStatusByEncryptedIdCommand, Result>
{
    private readonly IPlatformLeadRepository _leadRepository;
    private readonly ILeadActivityRepository _activityRepository;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;

    public UpdateLeadStatusByEncryptedIdCommandHandler(
        IPlatformLeadRepository leadRepository,
        ILeadActivityRepository activityRepository,
        IEntitlementsUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser)
    {
        _leadRepository = leadRepository;
        _activityRepository = activityRepository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(UpdateLeadStatusByEncryptedIdCommand request, CancellationToken ct)
    {
        var rawId = _idEncryption.TryDecrypt(request.EncryptedLeadId);
        if (rawId == null)
            return Error.Validation("invalid_id", "Invalid lead ID.");

        var lead = await _leadRepository.GetByIdAsync(rawId.Value, ct);
        if (lead == null)
            return Error.NotFound("lead_not_found", "Lead not found.");

        var previousStatus = lead.Status;

        lead.Status = request.NewStatus;
        lead.UpdatedAt = DateTime.UtcNow;

        if (!string.IsNullOrWhiteSpace(request.Notes))
            lead.Notes = request.Notes.Trim();

        if (request.NewStatus == LeadStatus.Converted)
            lead.ConvertedAt ??= DateTime.UtcNow;

        // ── Log Activity ─────────────────────────────────────────────────────
        var activityType = request.NewStatus == LeadStatus.Closed
            ? LeadActivityType.Closed
            : LeadActivityType.StatusChanged;

        await _activityRepository.AddAsync(new LeadActivity
        {
            LeadId = rawId.Value,
            Type = activityType,
            Summary = $"Status changed from {previousStatus} to {request.NewStatus}",
            Note = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            FromStatus = previousStatus,
            ToStatus = request.NewStatus,
            ActorAdminId = (_currentUser.IsAuthenticated && _currentUser.Id.HasValue)
                ? _idEncryption.Encrypt(_currentUser.Id.Value)
                : null,
            ActorName = _currentUser.IsAuthenticated ? (_currentUser.Username ?? "Admin") : "System",
            OccurredAt = DateTime.UtcNow,
        }, ct);

        // ── Save all in one transaction ───────────────────────────────────────
        await _leadRepository.UpdateAsync(lead, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
