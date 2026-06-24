// FILE-EXCEPTION: file length
using System.Net;
using System.Text.RegularExpressions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Emails;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using static Core.Application.Emails.ScripeEmailTheme;

namespace Entitlements.Application.Commands.Leads.SubmitContactSalesLead;

/// <summary>
/// Handler for SubmitContactSalesLeadCommand.
/// </summary>
public sealed class SubmitContactSalesLeadCommandHandler
    : IRequestHandler<SubmitContactSalesLeadCommand, Result<SubmitContactSalesLeadResult>>
{
    private const int DailyLeadCap = 1_000;
    private const int MaxMessageLength = 2_000;

    private readonly IPlatformLeadRepository _leadRepository;
    private readonly IEditionRepository _editionRepository;
    private readonly ILeadActivityRepository _activityRepository;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEmailSender _emailSender;
    private readonly ITenantUrlResolver _urlResolver;
    private readonly IConfiguration _configuration;
    private readonly ILocalizer _localizer;
    private readonly ITenantInfoResolver _tenantInfoResolver;
    private readonly ILogger<SubmitContactSalesLeadCommandHandler> _logger;

    public SubmitContactSalesLeadCommandHandler(
        IPlatformLeadRepository leadRepository,
        IEditionRepository editionRepository,
        ILeadActivityRepository activityRepository,
        IEntitlementsUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        IEmailSender emailSender,
        ITenantUrlResolver urlResolver,
        IConfiguration configuration,
        ILocalizer localizer,
        ITenantInfoResolver tenantInfoResolver,
        ILogger<SubmitContactSalesLeadCommandHandler> logger)
    {
        _leadRepository = leadRepository;
        _editionRepository = editionRepository;
        _activityRepository = activityRepository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _emailSender = emailSender;
        _urlResolver = urlResolver;
        _configuration = configuration;
        _localizer = localizer;
        _tenantInfoResolver = tenantInfoResolver;
        _logger = logger;
    }

    public async Task<Result<SubmitContactSalesLeadResult>> Handle(
        SubmitContactSalesLeadCommand request,
        CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var company = request.CompanyName.Trim();

        // 1. Active Tenant Check
        var subdomainCode = NormalizeSubdomain(company);

        // Check by generated subdomain code
        var tenantByCode = await _tenantInfoResolver.GetByCodeAsync(subdomainCode, ct);
        if (tenantByCode != null)
        {
            _logger.LogInformation("Contact-sales tenant check matched workspace with code {TenantCode} for company {Company}", subdomainCode, company);
            return Error.Conflict("workspace_exists", _localizer["error.workspaceExists"]);
        }

        // Check by exact company name
        var tenantsByName = await _tenantInfoResolver.SearchAsync(company, maxResults: 10, ct);
        var tenantByName = tenantsByName.FirstOrDefault(t => string.Equals(t.Name, company, StringComparison.OrdinalIgnoreCase));
        if (tenantByName != null)
        {
            _logger.LogInformation("Contact-sales tenant check matched workspace with name {TenantName} for company {Company}", tenantByName.Name, company);
            return Error.Conflict("workspace_exists", _localizer["error.workspaceExists"]);
        }

        // 2. Active Lead check & Colleague check
        Guid? parentLeadId = null;
        var activeLead = await _leadRepository.FindActiveLeadByCompanyAsync(company, ct);
        if (activeLead != null)
        {
            if (string.Equals(activeLead.Email, email, StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogInformation("Contact-sales active lead check matched exact duplicate email {Email} and company {Company} for lead {LeadId}", email, company, activeLead.Id);
                return Error.Conflict("duplicate_lead", _localizer["error.duplicateLead"]);
            }

            // Colleague submission: link to parent lead
            parentLeadId = activeLead.ParentLeadId ?? activeLead.Id;
            _logger.LogInformation("Contact-sales colleague submission detected. Linking new lead to parent lead {ParentLeadId} (active lead {ActiveLeadId})", parentLeadId, activeLead.Id);
        }

        var countToday = await _leadRepository.CountTodayAsync(ct);
        if (countToday >= DailyLeadCap)
        {
            _logger.LogWarning(
                "Contact-sales daily cap exceeded ({Count}/{Cap}); rejecting new lead submission",
                countToday, DailyLeadCap);

            return Error.Problem(
                "daily_cap_exceeded",
                "The system has reached its maximum lead intake for today. Please try again tomorrow.");
        }

        // Resolve the edition key to store and the friendly display name for the email
        string? editionKeyToStore = request.EditionKey?.Trim().ToLowerInvariant();
        string displayEditionName = "SCRIPE";

        if (!string.IsNullOrWhiteSpace(request.EditionKey))
        {
            var decrypted = _idEncryption.Decrypt(request.EditionKey);
            if (decrypted != Guid.Empty)
            {
                var edition = await _editionRepository.GetByIdAsync(decrypted, ct);
                if (edition != null)
                {
                    editionKeyToStore = edition.Name; // E.g., "general-ultimate"
                    displayEditionName = edition.DisplayNameEn ?? edition.Name;
                }
            }
            else
            {
                var (items, _) = await _editionRepository.GetPagedAsync(
                    page: 1,
                    pageSize: 5,
                    search: request.EditionKey,
                    includeRetired: false,
                    visibleToTenantId: null,
                    excludeSystemEditions: false,
                    ct: ct);

                var edition = items.FirstOrDefault(e =>
                    string.Equals(e.Name, request.EditionKey, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(e.DisplayNameEn, request.EditionKey, StringComparison.OrdinalIgnoreCase));

                if (edition != null)
                {
                    editionKeyToStore = edition.Name;
                    displayEditionName = edition.DisplayNameEn ?? edition.Name;
                }
                else
                {
                    displayEditionName = request.EditionKey;
                }
            }
        }

        var lead = new PlatformLead
        {
            Id = Guid.NewGuid(),
            CompanyName = company,
            ContactName = request.ContactName.Trim(),
            Email = email,
            Phone = request.Phone?.Trim(),
            EditionKey = editionKeyToStore,
            Message = request.Message?.Trim(),
            Status = LeadStatus.New,
            Source = LeadSource.Website,
            RequestedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            BusinessType = request.BusinessType?.Trim().ToLowerInvariant(),
            TeamSize = request.TeamSize?.Trim(),
            PrimaryPriority = request.PrimaryPriority?.Trim().ToLowerInvariant(),
            ParentLeadId = parentLeadId,
        };

        await _leadRepository.AddAsync(lead, ct);

        await _activityRepository.AddAsync(new LeadActivity
        {
            LeadId = lead.Id,
            Type = LeadActivityType.Submitted,
            Summary = $"Lead submitted from website by {lead.ContactName} ({lead.CompanyName})",
            ToStatus = LeadStatus.New,
            ActorName = lead.ContactName,
            OccurredAt = DateTime.UtcNow,
        }, ct);

        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Contact-sales lead submitted. LeadId={LeadId}, Email hash={EmailHash}, Company={Company}",
            lead.Id, email.GetHashCode(), company);

        await SendLeadEmailsAsync(lead, displayEditionName, ct);

        return new SubmitContactSalesLeadResult(
            LeadId: _idEncryption.Encrypt(lead.Id),
            IsDuplicate: false);
    }

    private async Task SendLeadEmailsAsync(PlatformLead lead, string displayEditionName, CancellationToken ct)
    {
        await SendProspectConfirmationAsync(lead, displayEditionName, ct);
        await SendSalesTeamAlertAsync(lead, displayEditionName, ct);
    }

    private async Task SendProspectConfirmationAsync(PlatformLead lead, string displayEditionName, CancellationToken ct)
    {
        try
        {
            var logoUrl = ScripeEmailTheme.LogoUrl(_urlResolver.GetPlatformUrl(""));
            var subject = $"We received your request - {lead.CompanyName}";
            var body = BuildProspectConfirmationEmail(
                lead.ContactName,
                lead.CompanyName,
                displayEditionName,
                logoUrl);

            await _emailSender.ForRole(EmailSenderRole.Sales).SendEmailAsync(lead.Email, subject, body, ct);
            _logger.LogInformation("Sent prospect confirmation email for lead {LeadId}", lead.Id);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to send prospect confirmation email for lead {LeadId}", lead.Id);
        }
    }

    private async Task SendSalesTeamAlertAsync(PlatformLead lead, string displayEditionName, CancellationToken ct)
    {
        try
        {
            var salesEmail = _configuration["Leads:SalesNotificationEmail"];
            if (string.IsNullOrWhiteSpace(salesEmail))
            {
                _logger.LogDebug("Leads:SalesNotificationEmail not configured; skipping sales team alert.");
                return;
            }

            var logoUrl = ScripeEmailTheme.LogoUrl(_urlResolver.GetPlatformUrl(""));
            var leadsUrl = _urlResolver.GetPlatformUrl("entitlements/leads");
            var subject = $"New Lead: {lead.CompanyName} ({lead.ContactName})";
            var body = BuildSalesTeamAlertEmail(lead, displayEditionName, leadsUrl, logoUrl);

            await _emailSender.ForRole(EmailSenderRole.Sales).SendEmailAsync(salesEmail, subject, body, ct);
            _logger.LogInformation("Sent sales team alert for lead {LeadId}", lead.Id);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to send sales team alert for lead {LeadId}", lead.Id);
        }
    }

    private static string BuildProspectConfirmationEmail(
        string contactName,
        string companyName,
        string? editionKey,
        string? logoUrl)
    {
        var safeName = Html(contactName);
        var safeCompany = Html(companyName);
        var safeEdition = Html(string.IsNullOrWhiteSpace(editionKey) ? "SCRIPE" : editionKey);
        var planText = string.IsNullOrWhiteSpace(editionKey)
            ? "SCRIPE"
            : $"the {Strong(safeEdition)} plan";

        var content = string.Concat(
            P($"Hi {Strong(safeName)},"),
            P($"Thank you for reaching out. We received your request for {planText} on behalf of {Strong(safeCompany)}."),
            Steps(
                ("Review", "Our sales team will review your request and company context."),
                ("Follow-up", "We will reach out within one business day."),
                ("Demo", $"We will tailor the conversation around {safeCompany}'s priorities.")),
            Callout(
                "You can reply to this email if there is anything urgent to add.",
                EmailTone.Info));

        return Page(
            "Request received",
            "Our team will be in touch shortly.",
            content,
            logoUrl,
            footerNote: "SCRIPE Enterprise Sales",
            preheader: $"We received {safeCompany}'s SCRIPE request.");
    }

    private static string BuildSalesTeamAlertEmail(
        PlatformLead lead,
        string displayEditionName,
        string leadsUrl,
        string? logoUrl)
    {
        var safeName = Html(lead.ContactName);
        var safeCompany = Html(lead.CompanyName);
        var safeEmail = Html(lead.Email);
        var safeEdition = Html(
            string.IsNullOrWhiteSpace(lead.EditionKey) ? "Not specified" : displayEditionName);
        var safeTeam = Html(
            string.IsNullOrWhiteSpace(lead.TeamSize) ? "Not specified" : lead.TeamSize);
        var safePriority = Html(
            string.IsNullOrWhiteSpace(lead.PrimaryPriority) ? "Not specified" : lead.PrimaryPriority);
        var safeBusiness = Html(
            string.IsNullOrWhiteSpace(lead.BusinessType) ? "Not specified" : lead.BusinessType);
        var safePhone = Html(
            string.IsNullOrWhiteSpace(lead.Phone) ? "Not provided" : lead.Phone);
        var safeSubmittedAt = Html(lead.RequestedAt.ToString("yyyy-MM-dd HH:mm 'UTC'"));

        var messageDisplay = "No message provided";
        if (!string.IsNullOrWhiteSpace(lead.Message))
        {
            var raw = lead.Message.Length > MaxMessageLength
                ? lead.Message[..MaxMessageLength] + "..."
                : lead.Message;
            messageDisplay = Html(raw);
        }

        var rows = Rows(
            Row("Contact", safeName),
            Row("Company", safeCompany),
            Row("Email", safeEmail),
            Row("Phone", safePhone),
            Row("Interested plan", safeEdition),
            Row("Team size", safeTeam),
            Row("Business type", safeBusiness),
            Row("Priority", safePriority),
            Row("Submitted", safeSubmittedAt));

        var content = string.Concat(
            P("A new contact-sales lead was submitted from the SCRIPE website."),
            Card(rows, "Lead details"),
            Callout(
                $"<strong>Message from prospect:</strong><br />{messageDisplay}",
                EmailTone.Warning),
            Button(leadsUrl, "Open Sales Leads"),
            Muted("Follow up within one business day for best conversion rates."));

        return Page(
            "New sales lead",
            "A prospect is waiting for follow-up.",
            content,
            logoUrl,
            footerNote: "Internal SCRIPE sales alert.",
            preheader: $"New lead: {safeCompany} ({safeName}).");
    }

    private static string Html(string? value) =>
        WebUtility.HtmlEncode(value ?? string.Empty) ?? string.Empty;

    private static string NormalizeSubdomain(string companyName)
    {
        if (string.IsNullOrWhiteSpace(companyName))
            return string.Empty;

        var text = companyName.Trim().ToLowerInvariant();
        text = Regex.Replace(text, @"\s+", "-");
        text = Regex.Replace(text, @"[^a-z0-9-]", "");
        text = Regex.Replace(text, @"-+", "-");
        text = text.Trim('-');

        if (text.Length > 63)
        {
            text = text[..63];
        }

        return text.ToUpperInvariant();
    }
}
