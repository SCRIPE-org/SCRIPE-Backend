// FILE-EXCEPTION: file length
using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Entitlements.Application.Abstractions;

namespace Entitlements.Application.Commands.Leads.ConvertLeadToTenant;

/// <summary>
/// Converts a qualified platform lead into a live tenant.
///
/// Flow:
///   1. Validate lead exists and is not already Converted or Closed.
///   2. Resolve the edition to assign:
///      a. If command.EditionId is provided → use it.
///      b. Else if lead.EditionKey → look it up from the edition repo.
///      c. Else → return validation error (edition is required).
///   3. Dispatch ITenantProvisioner.ProvisionAsync() — cross-module, no direct Identity reference.
///   4. Mark lead as Converted, store TenantId, add conversion note.
///   5. Save changes.
/// </summary>
public sealed class ConvertLeadToTenantCommandHandler
    : IRequestHandler<ConvertLeadToTenantCommand, Result<ConvertLeadToTenantResult>>
{
    private readonly IPlatformLeadRepository _leadRepository;
    private readonly IEditionRepository _editionRepository;
    private readonly ILeadActivityRepository _activityRepository;
    private readonly IFeatureOverrideRepository _featureOverrideRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ITenantProvisioner _tenantProvisioner;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<ConvertLeadToTenantCommandHandler> _logger;

    public ConvertLeadToTenantCommandHandler(
        IPlatformLeadRepository leadRepository,
        IEditionRepository editionRepository,
        ILeadActivityRepository activityRepository,
        IFeatureOverrideRepository featureOverrideRepository,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        ITenantProvisioner tenantProvisioner,
        ICurrentUser currentUser,
        ILogger<ConvertLeadToTenantCommandHandler> logger)
    {
        _leadRepository = leadRepository;
        _editionRepository = editionRepository;
        _activityRepository = activityRepository;
        _featureOverrideRepository = featureOverrideRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _tenantProvisioner = tenantProvisioner;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<Result<ConvertLeadToTenantResult>> Handle(
        ConvertLeadToTenantCommand request,
        CancellationToken ct)
    {
        // ── 1. Resolve + Validate Lead ─────────────────────────────────────────
        var decryptedLeadId = _idEncryption.TryDecrypt(request.LeadId);
        if (decryptedLeadId is null || decryptedLeadId == Guid.Empty)
            return Error.Validation("invalid_lead_id", "Invalid lead ID.");
        var leadId = decryptedLeadId.Value;

        var lead = await _leadRepository.GetByIdAsync(leadId, ct);
        if (lead == null)
            return Error.NotFound("lead_not_found", "Lead not found.");

        if (lead.Status == LeadStatus.Converted)
            return Error.Conflict("lead_already_converted",
                "This lead has already been converted to a tenant.");

        if (lead.Status == LeadStatus.Closed)
            return Error.Conflict("lead_is_closed",
                "A closed lead cannot be converted. Reopen or create a new lead.");

        // ── 2. Resolve Edition ID ──────────────────────────────────────────────
        string encryptedEditionId;

        if (!string.IsNullOrWhiteSpace(request.EditionId))
        {
            // Admin explicitly chose an edition override.
            encryptedEditionId = request.EditionId;
        }
        else if (!string.IsNullOrWhiteSpace(lead.EditionKey))
        {
            // Fall back: resolve the edition from the lead's EditionKey (= edition Name).
            var edition = await FindEditionByNameAsync(lead.EditionKey, ct);
            if (edition == null)
                return Error.NotFound("edition_not_found",
                    $"No active edition matches the key '{lead.EditionKey}'. Please select an edition manually.");

            encryptedEditionId = _idEncryption.Encrypt(edition.Id);
        }
        else
        {
            return Error.Validation("edition_required",
                "An edition must be selected before converting a lead to a tenant.");
        }

        // ── 3. Provision Tenant ────────────────────────────────────────────────
        var adminEmail = !string.IsNullOrWhiteSpace(request.AdminEmail)
            ? request.AdminEmail
            : lead.Email;

        // capture real prior status BEFORE mutating lead (used in activity log)
        var priorStatus = lead.Status;

        TenantProvisionResult provisionResult;
        try
        {
            provisionResult = await _tenantProvisioner.ProvisionAsync(
                name: lead.CompanyName,
                code: request.TenantCode,
                adminEmail: adminEmail,
                encryptedEditionId: encryptedEditionId,
                subscriptionType: request.SubscriptionType,
                currency: request.Currency,
                description: $"Converted from lead — {lead.ContactName}",
                negotiatedAmount: request.NegotiatedAmount,
                negotiatedCurrency: request.NegotiatedCurrency ?? request.Currency,
                skipPayment: request.SkipPayment,
                ct: ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Tenant provisioning failed for lead {LeadId} ({Company})",
                lead.Id, lead.CompanyName);

            return Error.Problem("provisioning_failed",
                $"Tenant creation failed: {ex.Message}");
        }

        // ── 4. Update Lead Record ──────────────────────────────────────────────
        lead.Status = LeadStatus.Converted;
        lead.ConvertedAt = DateTime.UtcNow;
        lead.ConvertedToTenantId = provisionResult.TenantId; // Encrypted tenant ID

        if (!string.IsNullOrWhiteSpace(request.ConversionNote))
        {
            var existingNotes = lead.Notes ?? string.Empty;
            var timestamp = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm");
            lead.Notes = string.IsNullOrEmpty(existingNotes)
                ? $"[{timestamp}] {request.ConversionNote}"
                : $"{existingNotes}\n[{timestamp}] {request.ConversionNote}";
        }

        await _leadRepository.UpdateAsync(lead, ct);

        // ── Log Conversion Activity ───────────────────────────────────────────
        await _activityRepository.AddAsync(new LeadActivity
        {
            LeadId = leadId,
            Type = LeadActivityType.Converted,
            Summary = $"Lead converted to tenant {provisionResult.TenantId}",
            Note = string.IsNullOrWhiteSpace(request.ConversionNote) ? null : request.ConversionNote.Trim(),
            FromStatus = priorStatus,
            ToStatus = LeadStatus.Converted,
            ActorAdminId = (_currentUser.IsAuthenticated && _currentUser.Id.HasValue)
                ? _idEncryption.Encrypt(_currentUser.Id.Value)
                : null,
            ActorName = _currentUser.IsAuthenticated ? (_currentUser.Username ?? "Admin") : "System",
            OccurredAt = DateTime.UtcNow,
        }, ct);

        // ── 5. Apply Feature Overrides (non-fatal) ────────────────────────────
        string? overrideWarning = null;
        if (request.FeatureOverrides is { Count: > 0 })
        {
            overrideWarning = await ApplyFeatureOverridesAsync(
                provisionResult.TenantId, request.FeatureOverrides, ct);
        }

        // saga compensation: if saving the lead update fails AFTER the tenant was already
        // created we log a critical alert so ops can reconcile rather than silently orphan
        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            _logger.LogCritical(ex,
                "SAGA PARTIAL FAILURE — tenant {TenantId} was provisioned for lead {LeadId} " +
                "but the lead status update failed. Manual reconciliation required.",
                provisionResult.TenantId, lead.Id);
            throw; // bubble so the controller returns 500; client knows to retry or contact support
        }

        _logger.LogInformation(
            "Lead {LeadId} ({Company}) converted to tenant {TenantId} by admin {AdminId}",
            lead.Id, lead.CompanyName, provisionResult.TenantId, provisionResult.AdminId);

        return new ConvertLeadToTenantResult(
            TenantId: provisionResult.TenantId,
            AdminId: provisionResult.AdminId,
            AdminUsername: provisionResult.AdminUsername,
            AdminEmail: provisionResult.AdminEmail,
            AccountSetupUrl: provisionResult.AccountSetupUrl,
            SubscriptionId: provisionResult.SubscriptionId,
            EditionAssignmentError: provisionResult.EditionAssignmentError ?? overrideWarning
        );
    }

    // ── Feature Override Application ─────────────────────────────────────────

    /// <summary>
    /// Decrypts and applies each feature override to the newly provisioned tenant.
    /// Non-fatal: if any override fails, we log a warning and continue.
    /// Returns a non-null warning string if any overrides could not be applied.
    /// </summary>
    private async Task<string?> ApplyFeatureOverridesAsync(
        string encryptedTenantId,
        Dictionary<string, string> overrides,
        CancellationToken ct)
    {
        var decryptedTenantId = _idEncryption.TryDecrypt(encryptedTenantId);
        if (decryptedTenantId is null || decryptedTenantId == Guid.Empty)
        {
            _logger.LogWarning("Feature overrides skipped: could not decrypt tenant ID {EncTenantId}",
                encryptedTenantId);
            return "Feature overrides could not be applied (invalid tenant ID).";
        }
        var tenantId = decryptedTenantId.Value;

        var applied = 0;
        var failed = 0;
        var actorAdminId = (_currentUser.IsAuthenticated && _currentUser.Id.HasValue)
            ? _currentUser.Id.Value
            : (Guid?)null;

        foreach (var (encryptedFeatureId, value) in overrides)
        {
            try
            {
                var decryptedFeatureId = _idEncryption.TryDecrypt(encryptedFeatureId);
                if (decryptedFeatureId is null || decryptedFeatureId == Guid.Empty)
                {
                    _logger.LogWarning("Skipping override for unresolvable feature key: {Key}", encryptedFeatureId);
                    failed++;
                    continue;
                }
                var featureId = decryptedFeatureId.Value;

                // Upsert: find existing (possibly soft-deleted) override or create new.
                var existing = await _featureOverrideRepository
                    .GetByTenantAndFeatureAsync(tenantId, featureId, includeDeleted: true, ct: ct);

                if (existing != null)
                {
                    existing.Value = value.Trim();
                    existing.IsDeleted = false;
                    existing.DeletedAt = null;
                    existing.Reason = "Applied during lead conversion";
                    _featureOverrideRepository.Update(existing);
                }
                else
                {
                    var newOverride = new TenantFeatureOverride
                    {
                        TenantId = tenantId,
                        FeatureId = featureId,
                        Value = value.Trim(),
                        Reason = "Applied during lead conversion",
                    };
                    await _featureOverrideRepository.AddAsync(newOverride, ct);
                }

                applied++;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Failed to apply feature override {Key}={Value} for tenant {TenantId}",
                    encryptedFeatureId, value, encryptedTenantId);
                failed++;
            }
        }

        _logger.LogInformation(
            "Feature overrides applied: {Applied} succeeded, {Failed} failed for tenant {TenantId}",
            applied, failed, encryptedTenantId);

        return failed > 0
            ? $"{failed} feature override(s) could not be applied. {applied} applied successfully."
            : null;
    }

    /// <summary>
    /// Resolve an edition by its Name (case-insensitive) from the edition catalog.
    /// Supports legacy keys, hyphens vs underscores, and DisplayNames.
    /// </summary>
    private async Task<Edition?> FindEditionByNameAsync(string editionKey, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(editionKey)) return null;

        var normalizedKey = editionKey.Trim().ToLowerInvariant().Replace('_', '-');

        // Map legacy names to system-default categories/tiers
        if (normalizedKey == "standard" || normalizedKey == "professional" || normalizedKey == "pro")
            normalizedKey = "general-pro";
        else if (normalizedKey == "ultra")
            normalizedKey = "general-ultra";
        else if (normalizedKey == "enterprise" || normalizedKey == "ultimate")
            normalizedKey = "general-enterprise";
        else if (normalizedKey == "free")
            normalizedKey = "general-free";

        // Query the database with the normalized search key.
        var (items, _) = await _editionRepository.GetPagedAsync(
            page: 1,
            pageSize: 50,
            search: normalizedKey,
            includeRetired: false,
            visibleToTenantId: null,
            excludeSystemEditions: false,
            ct: ct);

        // 1. Direct Name check
        var edition = items.FirstOrDefault(e =>
            string.Equals(e.Name, normalizedKey, StringComparison.OrdinalIgnoreCase) && e.IsActive);

        if (edition != null) return edition;

        // 2. DisplayNameEn/Ar check
        edition = items.FirstOrDefault(e =>
            (string.Equals(e.DisplayNameEn, editionKey, StringComparison.OrdinalIgnoreCase) ||
             string.Equals(e.DisplayNameAr, editionKey, StringComparison.OrdinalIgnoreCase)) && e.IsActive);

        if (edition != null) return edition;

        // 3. Loose fallback match (contains normalized key)
        edition = items.FirstOrDefault(e =>
            e.Name.Contains(normalizedKey, StringComparison.OrdinalIgnoreCase) && e.IsActive);

        return edition;
    }
}
