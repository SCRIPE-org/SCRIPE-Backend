using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.Leads.AddLeadNote;

/// <summary>
/// Appends a NoteAdded activity to the lead's timeline.
/// Does NOT change the lead's CRM status or any other field.
/// </summary>
public sealed class AddLeadNoteCommandHandler
    : IRequestHandler<AddLeadNoteCommand, Result>
{
    private readonly IPlatformLeadRepository _leadRepository;
    private readonly ILeadActivityRepository _activityRepository;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;

    public AddLeadNoteCommandHandler(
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

    public async Task<Result> Handle(AddLeadNoteCommand request, CancellationToken ct)
    {
        var decryptedLeadId = _idEncryption.TryDecrypt(request.LeadId);
        if (decryptedLeadId is null || decryptedLeadId == Guid.Empty)
            return Error.Validation("invalid_lead_id", "Invalid lead ID.");
        var leadId = decryptedLeadId.Value;

        var lead = await _leadRepository.GetByIdAsync(leadId, ct);
        if (lead is null)
            return Error.NotFound("lead_not_found", "Lead not found.");

        var actorName = _currentUser.IsAuthenticated
            ? (_currentUser.Username ?? "Admin")
            : "System";

        await _activityRepository.AddAsync(new LeadActivity
        {
            LeadId = leadId,
            Type = LeadActivityType.NoteAdded,
            Summary = $"Note added by {actorName}",
            Note = request.Note.Trim(),
            ActorName = actorName,
            ActorAdminId = _currentUser.IsAuthenticated && _currentUser.Id.HasValue
                ? _idEncryption.Encrypt(_currentUser.Id.Value)
                : null,
            OccurredAt = DateTime.UtcNow,
        }, ct);

        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
