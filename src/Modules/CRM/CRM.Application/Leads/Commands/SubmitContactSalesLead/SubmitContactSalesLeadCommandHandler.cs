using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Emails;
using Core.Application.Localization;
using Core.Domain.Enums;
using CRM.Application.Abstractions;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using static Core.Application.Emails.ScripeEmailTheme;

namespace CRM.Application.Leads.Commands.SubmitContactSalesLead;

/// <summary>
/// Handler for SubmitContactSalesLeadCommand in CRM.
/// Creates a CRM lead scoped to SCRIPE HQ context, checks daily rate limits and active duplicates,
/// records an initial sales timeline activity, and triggers prospect confirmation and sales team alert emails.
/// </summary>
public sealed class SubmitContactSalesLeadCommandHandler
    : IRequestHandler<SubmitContactSalesLeadCommand, Result<SubmitContactSalesLeadResult>>
{
    private const int DailyLeadCap = 1_000;
    private const int MaxMessageLength = 2_000;
    private static readonly Guid DefaultHqTenantId = new("944caec0-f3fd-454c-878a-da833a3c7c6c");

    private readonly ICrmLeadRepository _leadRepository;
    private readonly ICrmSalesActivityRepository _activityRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEmailSender _emailSender;
    private readonly ITenantUrlResolver _urlResolver;
    private readonly IConfiguration _configuration;
    private readonly ILocalizer _localizer;
    private readonly ITenantInfoResolver _tenantInfoResolver;
    private readonly ILogger<SubmitContactSalesLeadCommandHandler> _logger;

    public SubmitContactSalesLeadCommandHandler(
        ICrmLeadRepository leadRepository,
        ICrmSalesActivityRepository activityRepository,
        ICRMUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        IEmailSender emailSender,
        ITenantUrlResolver urlResolver,
        IConfiguration configuration,
        ILocalizer localizer,
        ITenantInfoResolver tenantInfoResolver,
        ILogger<SubmitContactSalesLeadCommandHandler> logger)
    {
        _leadRepository = leadRepository;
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

        // 1. Active Tenant / Workspace Check
        var subdomainCode = NormalizeSubdomain(company);
        var tenantByCode = await _tenantInfoResolver.GetByCodeAsync(subdomainCode, ct);
        if (tenantByCode != null)
        {
            _logger.LogInformation("Contact-sales tenant check matched workspace with code {TenantCode} for company {Company}", subdomainCode, company);
            return Error.Conflict("workspace_exists", _localizer["error.workspaceExists"]);
        }

        var tenantsByName = await _tenantInfoResolver.SearchAsync(company, maxResults: 10, ct);
        var tenantByName = tenantsByName.FirstOrDefault(t => string.Equals(t.Name, company, StringComparison.OrdinalIgnoreCase));
        if (tenantByName != null)
        {
            _logger.LogInformation("Contact-sales tenant check matched workspace with name {TenantName} for company {Company}", tenantByName.Name, company);
            return Error.Conflict("workspace_exists", _localizer["error.workspaceExists"]);
        }

        // 2. Active Lead & Deduplication Check
        var activeLead = await _leadRepository.FindActiveLeadByCompanyOrEmailAsync(company, email, ct);
        if (activeLead != null)
        {
            if (string.Equals(activeLead.Email, email, StringComparison.OrdinalIgnoreCase))
            {
                if (activeLead.CreatedAt >= DateTime.UtcNow.AddDays(-7))
                {
                    _logger.LogInformation("Contact-sales deduplication matched active lead {LeadId} within 7 days for {Email} / {Company}", activeLead.Id, email, company);
                    return new SubmitContactSalesLeadResult(
                        LeadId: _idEncryption.Encrypt(activeLead.Id),
                        IsDuplicate: true);
                }

                _logger.LogInformation("Contact-sales active lead check matched duplicate email {Email} and company {Company} for lead {LeadId}", email, company, activeLead.Id);
                return Error.Conflict("duplicate_lead", _localizer["error.duplicateLead"]);
            }
        }

        // 3. System-wide daily intake cap check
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

        // 4. Resolve HQ Tenant Context
        var hqTenantId = Guid.TryParse(_configuration["CRM:HqTenantId"], out var parsedHq) && parsedHq != Guid.Empty
            ? parsedHq
            : DefaultHqTenantId;

        // 5. Compose Notes and Metadata
        var sb = new StringBuilder();
        if (!string.IsNullOrWhiteSpace(request.Message))
        {
            sb.AppendLine(request.Message.Trim());
        }
        if (!string.IsNullOrWhiteSpace(request.EditionKey))
        {
            sb.AppendLine($"[Interested Edition: {request.EditionKey.Trim()}]");
        }
        if (!string.IsNullOrWhiteSpace(request.BusinessType))
        {
            sb.AppendLine($"[Business Type: {request.BusinessType.Trim()}]");
        }
        if (!string.IsNullOrWhiteSpace(request.TeamSize))
        {
            sb.AppendLine($"[Team Size: {request.TeamSize.Trim()}]");
        }
        if (!string.IsNullOrWhiteSpace(request.PrimaryPriority))
        {
            sb.AppendLine($"[Primary Priority: {request.PrimaryPriority.Trim()}]");
        }
        var combinedNotes = sb.ToString().Trim();

        var displayEditionName = string.IsNullOrWhiteSpace(request.EditionKey)
            ? "SCRIPE Enterprise"
            : request.EditionKey.Trim();

        var lead = new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = hqTenantId,
            CompanyName = company,
            ContactName = request.ContactName.Trim(),
            Title = $"Contact Sales Inquiry — {company}",
            Email = email,
            Phone = request.Phone?.Trim(),
            Notes = combinedNotes.Length > 4000 ? combinedNotes[..4000] : combinedNotes,
            Status = LeadStatus.New,
            Source = "Website",
            SourceCode = "Website",
            SourceReference = request.EditionKey?.Trim(),
            Currency = "USD"
        };

        await _leadRepository.AddAsync(lead, ct);

        // 6. Record Initial Sales Activity
        var activity = new CrmSalesActivity
        {
            Id = Guid.NewGuid(),
            TenantId = hqTenantId,
            LeadId = lead.Id,
            ActivityKind = SalesActivityKind.Note,
            Summary = $"Contact Sales lead submitted from website by {lead.ContactName} ({lead.CompanyName})",
            BodyText = combinedNotes,
            ActorDisplaySnapshot = "Website Prospect",
            OccurredAtUtc = DateTime.UtcNow
        };

        await _activityRepository.AddAsync(activity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Contact-sales CRM lead submitted. LeadId={LeadId}, Email hash={EmailHash}, Company={Company}",
            lead.Id, email.GetHashCode(), company);

        // 7. Send Emails
        await SendLeadEmailsAsync(lead, displayEditionName, request, ct);

        return new SubmitContactSalesLeadResult(
            LeadId: _idEncryption.Encrypt(lead.Id),
            IsDuplicate: false);
    }

    private async Task SendLeadEmailsAsync(
        CrmLead lead,
        string displayEditionName,
        SubmitContactSalesLeadCommand request,
        CancellationToken ct)
    {
        await SendProspectConfirmationAsync(lead, displayEditionName, ct);
        await SendSalesTeamAlertAsync(lead, displayEditionName, request, ct);
    }

    private async Task SendProspectConfirmationAsync(CrmLead lead, string displayEditionName, CancellationToken ct)
    {
        try
        {
            var logoUrl = ScripeEmailTheme.LogoUrl(_urlResolver.GetPlatformUrl(""));
            var subject = $"We received your request - {lead.CompanyName}";
            var body = BuildProspectConfirmationEmail(
                lead.ContactName ?? lead.CompanyName ?? "Valued Partner",
                lead.CompanyName ?? "your organization",
                displayEditionName,
                logoUrl);

            await _emailSender.ForRole(EmailSenderRole.Sales).SendEmailAsync(lead.Email!, subject, body, ct);
            _logger.LogInformation("Sent prospect confirmation email for CRM lead {LeadId}", lead.Id);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to send prospect confirmation email for CRM lead {LeadId}", lead.Id);
        }
    }

    private async Task SendSalesTeamAlertAsync(
        CrmLead lead,
        string displayEditionName,
        SubmitContactSalesLeadCommand request,
        CancellationToken ct)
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
            var leadsUrl = _urlResolver.GetPlatformUrl("crm/leads");
            var subject = $"New CRM Lead: {lead.CompanyName} ({lead.ContactName})";
            var body = BuildSalesTeamAlertEmail(lead, displayEditionName, leadsUrl, logoUrl, request);

            await _emailSender.ForRole(EmailSenderRole.Sales).SendEmailAsync(salesEmail, subject, body, ct);
            _logger.LogInformation("Sent sales team alert for CRM lead {LeadId}", lead.Id);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to send sales team alert for CRM lead {LeadId}", lead.Id);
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
        CrmLead lead,
        string displayEditionName,
        string leadsUrl,
        string? logoUrl,
        SubmitContactSalesLeadCommand request)
    {
        var safeName = Html(lead.ContactName);
        var safeCompany = Html(lead.CompanyName);
        var safeEmail = Html(lead.Email);
        var safeEdition = Html(
            string.IsNullOrWhiteSpace(lead.SourceReference) ? "Not specified" : displayEditionName);
        var safeTeam = Html(
            string.IsNullOrWhiteSpace(request.TeamSize) ? "Not specified" : request.TeamSize);
        var safePriority = Html(
            string.IsNullOrWhiteSpace(request.PrimaryPriority) ? "Not specified" : request.PrimaryPriority);
        var safeBusiness = Html(
            string.IsNullOrWhiteSpace(request.BusinessType) ? "Not specified" : request.BusinessType);
        var safePhone = Html(
            string.IsNullOrWhiteSpace(lead.Phone) ? "Not provided" : lead.Phone);
        var safeSubmittedAt = Html(DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm 'UTC'"));

        var messageDisplay = "No message provided";
        if (!string.IsNullOrWhiteSpace(request.Message))
        {
            var raw = request.Message.Length > MaxMessageLength
                ? request.Message[..MaxMessageLength] + "..."
                : request.Message;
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
            Button(leadsUrl, "Open CRM Leads"),
            Muted("Follow up within one business day for best conversion rates."));

        return Page(
            "New sales lead",
            "A prospect is waiting for follow-up.",
            content,
            logoUrl,
            footerNote: "Internal SCRIPE sales alert.",
            preheader: $"New CRM lead: {safeCompany} ({safeName}).");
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
