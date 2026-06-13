using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Leads.CreateLead;

/// <summary>
/// Handler for admin-initiated lead creation.
///
/// Flow:
///   1. Sanitize + validate inputs.
///   2. Build PlatformLead with Source = Admin.
///   3. Persist + log activity.
///   4. Return encrypted lead ID.
/// </summary>
public sealed class CreateLeadCommandHandler
    : IRequestHandler<CreateLeadCommand, Result<string>>
{
    private readonly IPlatformLeadRepository _leadRepository;
    private readonly ILeadActivityRepository _activityRepository;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<CreateLeadCommandHandler> _logger;

    public CreateLeadCommandHandler(
        IPlatformLeadRepository leadRepository,
        ILeadActivityRepository activityRepository,
        IEntitlementsUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ILogger<CreateLeadCommandHandler> logger)
    {
        _leadRepository = leadRepository;
        _activityRepository = activityRepository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<Result<string>> Handle(
        CreateLeadCommand request,
        CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var company = request.CompanyName.Trim();

        // Basic validation
        if (string.IsNullOrWhiteSpace(company))
            return Error.Validation("company_required", "Company name is required.");

        if (string.IsNullOrWhiteSpace(request.ContactName))
            return Error.Validation("contact_required", "Contact name is required.");

        if (string.IsNullOrWhiteSpace(email))
            return Error.Validation("email_required", "Email is required.");

        // ── Create lead ────────────────────────────────────────────────────────
        var lead = new PlatformLead
        {
            Id              = Guid.NewGuid(),
            CompanyName     = company,
            ContactName     = request.ContactName.Trim(),
            Email           = email,
            Phone           = request.Phone?.Trim(),
            EditionKey      = request.EditionKey?.Trim().ToLowerInvariant(),
            Message         = request.Message?.Trim(),
            Notes           = request.Notes?.Trim(),
            Status          = LeadStatus.New,
            Source          = LeadSource.Admin,
            RequestedAt     = DateTime.UtcNow,
            UpdatedAt       = DateTime.UtcNow,
            BusinessType    = request.BusinessType?.Trim().ToLowerInvariant(),
            TeamSize        = request.TeamSize?.Trim(),
            PrimaryPriority = request.PrimaryPriority?.Trim().ToLowerInvariant(),
        };

        await _leadRepository.AddAsync(lead, ct);

        // ── Log creation activity ──────────────────────────────────────────────
        var actorName = _currentUser.IsAuthenticated
            ? (_currentUser.Username ?? "Admin")
            : "System";

        await _activityRepository.AddAsync(new LeadActivity
        {
            LeadId    = lead.Id,
            Type      = LeadActivityType.Submitted,
            Summary   = $"Lead created manually by admin ({actorName})",
            ToStatus  = LeadStatus.New,
            ActorName = actorName,
            ActorAdminId = (_currentUser.IsAuthenticated && _currentUser.Id.HasValue)
                ? _idEncryption.Encrypt(_currentUser.Id.Value)
                : null,
            OccurredAt = DateTime.UtcNow,
        }, ct);

        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Admin lead created by {Actor}. LeadId={LeadId}, Company={Company}",
            actorName, lead.Id, company);

        return _idEncryption.Encrypt(lead.Id);
    }
}
