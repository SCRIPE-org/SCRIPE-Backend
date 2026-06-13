using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Leads.AssignLead;

/// <summary>
/// Assigns or unassigns a sales lead to an admin user.
///
/// Flow:
///   1. Decrypt + validate the lead ID.
///   2. If AdminId is provided, decrypt it to a Guid.
///   3. Update AssignedToAdminId (null = unassign).
///   4. Log an Assigned activity entry.
///   5. Save via UoW.
/// </summary>
public sealed class AssignLeadCommandHandler
    : IRequestHandler<AssignLeadCommand, Result>
{
    private readonly IPlatformLeadRepository _leadRepository;
    private readonly ILeadActivityRepository _activityRepository;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<AssignLeadCommandHandler> _logger;

    public AssignLeadCommandHandler(
        IPlatformLeadRepository leadRepository,
        ILeadActivityRepository activityRepository,
        IEntitlementsUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ILogger<AssignLeadCommandHandler> logger)
    {
        _leadRepository = leadRepository;
        _activityRepository = activityRepository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<Result> Handle(
        AssignLeadCommand request,
        CancellationToken ct)
    {
        // ── 1. Resolve lead ────────────────────────────────────────────────────
        var leadId = _idEncryption.Decrypt(request.LeadId);
        if (leadId == Guid.Empty)
            return Error.Validation("invalid_lead_id", "Invalid lead ID.");

        var lead = await _leadRepository.GetByIdAsync(leadId, ct);
        if (lead == null)
            return Error.NotFound("lead_not_found", "Lead not found.");

        // ── 2. Resolve admin ID ────────────────────────────────────────────────
        Guid? adminId = null;
        if (!string.IsNullOrWhiteSpace(request.AdminId))
        {
            adminId = _idEncryption.Decrypt(request.AdminId);
            if (adminId == Guid.Empty)
                return Error.Validation("invalid_admin_id", "Invalid admin ID.");
        }

        var previousAdminId = lead.AssignedToAdminId;

        // ── 3. Update assignment ───────────────────────────────────────────────
        lead.AssignedToAdminId = adminId;
        lead.UpdatedAt = DateTime.UtcNow;

        await _leadRepository.UpdateAsync(lead, ct);

        // ── 4. Log activity ────────────────────────────────────────────────────
        var actorName = _currentUser.IsAuthenticated
            ? (_currentUser.Username ?? "Admin")
            : "System";

        var summary = adminId.HasValue
            ? $"Lead assigned to admin {request.AdminId} by {actorName}"
            : $"Lead unassigned (cleared) by {actorName}";

        await _activityRepository.AddAsync(new LeadActivity
        {
            LeadId       = leadId,
            Type         = LeadActivityType.Assigned,
            Summary      = summary,
            Note         = request.Note?.Trim(),
            ActorName    = actorName,
            ActorAdminId = (_currentUser.IsAuthenticated && _currentUser.Id.HasValue)
                ? _idEncryption.Encrypt(_currentUser.Id.Value)
                : null,
            OccurredAt   = DateTime.UtcNow,
        }, ct);

        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Lead {LeadId} assignment changed from {OldAdmin} to {NewAdmin} by {Actor}",
            leadId, previousAdminId, adminId, actorName);

        return Result.Success();
    }
}
