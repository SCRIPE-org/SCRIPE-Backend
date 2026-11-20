using System.Net;
using System.Text.RegularExpressions;
using Core.Application.Emails;
using Core.Domain.Enums;
using CRM.Domain.Entities;
using Microsoft.Extensions.Logging;
using static Core.Application.Emails.ScripeEmailTheme;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Email composition, dispatch, and subdomain normalization helpers for <see cref="SubmitContactSalesLeadCommandHandler"/>.
/// </summary>
public sealed partial class SubmitContactSalesLeadCommandHandler
{
    private async Task SendLeadEmailsAsync(
        CrmLead lead,
        string displayEditionName,
        SubmitContactSalesLeadCommand request,
        CancellationToken ct
    )
    {
        await SendProspectConfirmationAsync(lead, displayEditionName, ct);
        await SendSalesTeamAlertAsync(lead, displayEditionName, request, ct);
    }

    private async Task SendProspectConfirmationAsync(
        CrmLead lead,
        string displayEditionName,
        CancellationToken ct
    )
    {
        try
        {
            var logoUrl = ScripeEmailTheme.LogoUrl(_urlResolver.GetPlatformUrl(""));
            var subject = $"We received your request - {lead.CompanyName}";
            var body = BuildProspectConfirmationEmail(
                lead.ContactName ?? lead.CompanyName ?? "Valued Partner",
                lead.CompanyName ?? "your organization",
                displayEditionName,
                logoUrl
            );

            await _emailSender
                .ForRole(EmailSenderRole.Sales)
                .SendEmailAsync(lead.Email!, subject, body, ct);
            _logger.LogInformation(
                "Sent prospect confirmation email for CRM lead {LeadId}",
                lead.Id
            );
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to send prospect confirmation email for CRM lead {LeadId}",
                lead.Id
            );
        }
    }

    private async Task SendSalesTeamAlertAsync(
        CrmLead lead,
        string displayEditionName,
        SubmitContactSalesLeadCommand request,
        CancellationToken ct
    )
    {
        try
        {
            var salesEmail = _configuration["Leads:SalesNotificationEmail"];
            if (string.IsNullOrWhiteSpace(salesEmail))
            {
                _logger.LogDebug(
                    "Leads:SalesNotificationEmail not configured; skipping sales team alert."
                );
                return;
            }

            var logoUrl = ScripeEmailTheme.LogoUrl(_urlResolver.GetPlatformUrl(""));
            var leadsUrl = _urlResolver.GetPlatformUrl("crm/leads");
            var subject = $"New CRM Lead: {lead.CompanyName} ({lead.ContactName})";
            var body = BuildSalesTeamAlertEmail(
                lead,
                displayEditionName,
                leadsUrl,
                logoUrl,
                request
            );

            await _emailSender
                .ForRole(EmailSenderRole.Sales)
                .SendEmailAsync(salesEmail, subject, body, ct);
            _logger.LogInformation("Sent sales team alert for CRM lead {LeadId}", lead.Id);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to send sales team alert for CRM lead {LeadId}",
                lead.Id
            );
        }
    }

    private static string BuildProspectConfirmationEmail(
        string contactName,
        string companyName,
        string? editionKey,
        string? logoUrl
    )
    {
        var safeName = Html(contactName);
        var safeCompany = Html(companyName);
        var safeEdition = Html(string.IsNullOrWhiteSpace(editionKey) ? "SCRIPE" : editionKey);
        var planText = string.IsNullOrWhiteSpace(editionKey)
            ? "SCRIPE"
            : $"the {Strong(safeEdition)} plan";

        var content = string.Concat(
            P($"Hi {Strong(safeName)},"),
            P(
                $"Thank you for reaching out. We received your request for {planText} on behalf of {Strong(safeCompany)}."
            ),
            Steps(
                ("Review", "Our sales team will review your request and company context."),
                ("Follow-up", "We will reach out within one business day."),
                ("Demo", $"We will tailor the conversation around {safeCompany}'s priorities.")
            ),
            Callout(
                "You can reply to this email if there is anything urgent to add.",
                EmailTone.Info
            )
        );

        return Page(
            "Request received",
            "Our team will be in touch shortly.",
            content,
            logoUrl,
            footerNote: "SCRIPE Enterprise Sales",
            preheader: $"We received {safeCompany}'s SCRIPE request."
        );
    }

    private static string BuildSalesTeamAlertEmail(
        CrmLead lead,
        string displayEditionName,
        string leadsUrl,
        string? logoUrl,
        SubmitContactSalesLeadCommand request
    )
    {
        var safeName = Html(lead.ContactName);
        var safeCompany = Html(lead.CompanyName);
        var safeEmail = Html(lead.Email);
        var safeEdition = Html(
            string.IsNullOrWhiteSpace(lead.SourceReference) ? "Not specified" : displayEditionName
        );
        var safeTeam = Html(
            string.IsNullOrWhiteSpace(request.TeamSize) ? "Not specified" : request.TeamSize
        );
        var safePriority = Html(
            string.IsNullOrWhiteSpace(request.PrimaryPriority)
                ? "Not specified"
                : request.PrimaryPriority
        );
        var safeBusiness = Html(
            string.IsNullOrWhiteSpace(request.BusinessType) ? "Not specified" : request.BusinessType
        );
        var safePhone = Html(string.IsNullOrWhiteSpace(lead.Phone) ? "Not provided" : lead.Phone);
        var safeSubmittedAt = Html(DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm 'UTC'"));

        var messageDisplay = "No message provided";
        if (!string.IsNullOrWhiteSpace(request.Message))
        {
            var raw =
                request.Message.Length > MaxMessageLength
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
            Row("Submitted", safeSubmittedAt)
        );

        var content = string.Concat(
            P("A new contact-sales lead was submitted from the SCRIPE website."),
            Card(rows, "Lead details"),
            Callout(
                $"<strong>Message from prospect:</strong><br />{messageDisplay}",
                EmailTone.Warning
            ),
            Button(leadsUrl, "Open CRM Leads"),
            Muted("Follow up within one business day for best conversion rates.")
        );

        return Page(
            "New sales lead",
            "A prospect is waiting for follow-up.",
            content,
            logoUrl,
            footerNote: "Internal SCRIPE sales alert.",
            preheader: $"New CRM lead: {safeCompany} ({safeName})."
        );
    }

    private static string Html(string? value) =>
        WebUtility.HtmlEncode(value ?? string.Empty) ?? string.Empty;

    private static string NormalizeSubdomain(string companyName)
    {
        if (string.IsNullOrWhiteSpace(companyName))
            return string.Empty;

        var text = companyName.Trim().ToLowerInvariant();
        text = MyRegex().Replace(text, "-");
        text = MyRegex1().Replace(text, "");
        text = MyRegex2().Replace(text, "-");
        text = text.Trim('-');

        if (text.Length > 63)
        {
            text = text[..63];
        }

        return text.ToUpperInvariant();
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex MyRegex();

    [GeneratedRegex(@"[^a-z0-9-]")]
    private static partial Regex MyRegex1();

    [GeneratedRegex(@"-+")]
    private static partial Regex MyRegex2();
}
