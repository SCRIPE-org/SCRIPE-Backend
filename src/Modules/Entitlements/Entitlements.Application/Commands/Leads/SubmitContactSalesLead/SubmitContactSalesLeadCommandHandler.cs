
using System.Net;
using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Leads.SubmitContactSalesLead;

/// <summary>
/// Handler for SubmitContactSalesLeadCommand.
///
/// Implements:
///   1. Deduplication — same email+company within 7 days → returns existing lead ID.
///   2. Daily cap     — 1 000 leads per UTC day → fail with "daily_cap_exceeded".
///   3. Persistence   — creates PlatformLead and saves via UoW.
///   4. Emails        — sends prospect confirmation + internal sales-team alert (fire-and-forget).
/// </summary>
public sealed class SubmitContactSalesLeadCommandHandler
    : IRequestHandler<SubmitContactSalesLeadCommand, Result<SubmitContactSalesLeadResult>>
{
    private const int DailyLeadCap = 1_000;

    private readonly IPlatformLeadRepository _leadRepository;
    private readonly ILeadActivityRepository _activityRepository;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEmailSender _emailSender;
    private readonly IConfiguration _configuration;
    private readonly ILogger<SubmitContactSalesLeadCommandHandler> _logger;

    public SubmitContactSalesLeadCommandHandler(
        IPlatformLeadRepository leadRepository,
        ILeadActivityRepository activityRepository,
        IEntitlementsUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        IEmailSender emailSender,
        IConfiguration configuration,
        ILogger<SubmitContactSalesLeadCommandHandler> logger)
    {
        _leadRepository = leadRepository;
        _activityRepository = activityRepository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _emailSender = emailSender;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<Result<SubmitContactSalesLeadResult>> Handle(
        SubmitContactSalesLeadCommand request,
        CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var company = request.CompanyName.Trim();

        // ── 1. Deduplication check (7-day window) ──
        var duplicate = await _leadRepository.FindDuplicateAsync(email, company, 168, ct);
        if (duplicate != null)
        {
            _logger.LogInformation(
                "Contact-sales lead duplicate: email hash={EmailHash}, company={Company} — returning existing lead {LeadId}",
                email.GetHashCode(), company, duplicate.Id);

            return new SubmitContactSalesLeadResult(
                LeadId: _idEncryption.Encrypt(duplicate.Id),
                IsDuplicate: true);
        }

        // ── 2. Daily cap check ──
        var countToday = await _leadRepository.CountTodayAsync(ct);
        if (countToday >= DailyLeadCap)
        {
            _logger.LogWarning(
                "Contact-sales daily cap exceeded ({Count}/{Cap}) — rejecting new lead submission",
                countToday, DailyLeadCap);

            return Error.Problem("daily_cap_exceeded",
                "The system has reached its maximum lead intake for today. Please try again tomorrow.");
        }

        // ── 3. Create new lead ──
        var lead = new PlatformLead
        {
            Id = Guid.NewGuid(),
            CompanyName = company,
            ContactName = request.ContactName.Trim(),
            Email = email,
            Phone = request.Phone?.Trim(),
            EditionKey = request.EditionKey?.Trim().ToLowerInvariant(),
            Message = request.Message?.Trim(),
            Status = LeadStatus.New,
            Source = LeadSource.Website,
            RequestedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            // Discovery intelligence — CRM data only, never affects pricing/access
            BusinessType = request.BusinessType?.Trim().ToLowerInvariant(),
            TeamSize = request.TeamSize?.Trim(),
            PrimaryPriority = request.PrimaryPriority?.Trim().ToLowerInvariant(),
        };

        await _leadRepository.AddAsync(lead, ct);

        // Log the initial "Submitted" activity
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

        // ── 4. Fire-and-forget: prospect confirmation + sales alert ──
        _ = SendLeadEmailsAsync(lead);

        return new SubmitContactSalesLeadResult(
            LeadId: _idEncryption.Encrypt(lead.Id),
            IsDuplicate: false);
    }

    // ── Email helpers ──────────────────────────────────────────────────────────

    private async Task SendLeadEmailsAsync(PlatformLead lead)
    {
        // 1. Prospect confirmation
        await SendProspectConfirmationAsync(lead);

        // 2. Internal sales-team alert
        await SendSalesTeamAlertAsync(lead);
    }

    private async Task SendProspectConfirmationAsync(PlatformLead lead)
    {
        try
        {
            var subject = $"We received your request — {lead.CompanyName}";
            var body = BuildProspectConfirmationEmail(lead.ContactName, lead.CompanyName, lead.EditionKey);
            await _emailSender.ForRole(EmailSenderRole.Sales).SendEmailAsync(lead.Email, subject, body);
            _logger.LogInformation("Sent prospect confirmation email to {Email}", lead.Email);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to send prospect confirmation email to {Email}", lead.Email);
        }
    }

    private async Task SendSalesTeamAlertAsync(PlatformLead lead)
    {
        try
        {
            var salesEmail = _configuration["Leads:SalesNotificationEmail"];
            if (string.IsNullOrWhiteSpace(salesEmail))
            {
                _logger.LogDebug("Leads:SalesNotificationEmail not configured — skipping sales team alert.");
                return;
            }

            var subject = $"🔔 New Lead: {lead.CompanyName} ({lead.ContactName})";
            var body = BuildSalesTeamAlertEmail(lead);
            await _emailSender.ForRole(EmailSenderRole.Sales).SendEmailAsync(salesEmail, subject, body);
            _logger.LogInformation("Sent sales team alert to {SalesEmail} for lead {LeadId}", salesEmail, lead.Id);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to send sales team alert for lead {LeadId}", lead.Id);
        }
    }

    private static string BuildProspectConfirmationEmail(
        string contactName, string companyName, string? editionKey)
    {
        // security: encode all user-supplied values before interpolating into HTML
        var safeName = WebUtility.HtmlEncode(contactName);
        var safeCompany = WebUtility.HtmlEncode(companyName);
        var editionNote = string.IsNullOrWhiteSpace(editionKey)
            ? "our platform"
            : $"the <strong>{WebUtility.HtmlEncode(editionKey)}</strong> plan";

        return $"""
            <!DOCTYPE html>
            <html lang="en">
            <head><meta charset="UTF-8"><meta name="viewport" content="width=device-width, initial-scale=1.0"></head>
            <body style="font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, Arial, sans-serif; background: #0f172a; padding: 0; margin: 0;">
              <div style="max-width: 600px; margin: 0 auto; padding: 40px 20px;">
                <div style="background: linear-gradient(135deg, #6366f1 0%, #4f46e5 50%, #3730a3 100%); border-radius: 16px 16px 0 0; padding: 40px 32px; text-align: center;">
                  <h1 style="color: #ffffff; font-size: 26px; font-weight: 700; margin: 0 0 8px;">Request Received! ✅</h1>
                  <p style="color: rgba(255,255,255,0.9); font-size: 15px; margin: 0;">Our team will be in touch with you shortly.</p>
                </div>
                <div style="background: #ffffff; padding: 36px 32px; border-left: 1px solid #e5e7eb; border-right: 1px solid #e5e7eb;">
                  <p style="color: #374151; font-size: 15px; line-height: 1.7; margin: 0 0 24px;">
                    Hi <strong>{safeName}</strong>,<br/><br/>
                    Thank you for reaching out! We&#8217;ve received your request for {editionNote} on behalf of
                    <strong>{safeCompany}</strong>.
                  </p>
                  <div style="background: #f0f9ff; border: 1px solid #bae6fd; border-left: 4px solid #0ea5e9; border-radius: 8px; padding: 20px; margin: 0 0 24px;">
                    <p style="color: #0369a1; font-size: 14px; font-weight: 600; margin: 0 0 8px;">What happens next?</p>
                    <ul style="color: #374151; font-size: 14px; line-height: 2; padding-left: 20px; margin: 0;">
                      <li>A member of our sales team will review your request</li>
                      <li>We&#8217;ll reach out within <strong>1 business day</strong></li>
                      <li>We&#8217;ll schedule a personalized demo tailored to {safeCompany}</li>
                      <li>We&#8217;ll answer any pricing or feature questions you have</li>
                    </ul>
                  </div>
                  <p style="color: #6b7280; font-size: 13px; line-height: 1.6; margin: 0;">
                    Can&#8217;t wait? Reply to this email to speak with our team directly.
                  </p>
                </div>
                <div style="background: #f8fafc; border: 1px solid #e5e7eb; border-top: none; border-radius: 0 0 16px 16px; padding: 20px 32px; text-align: center;">
                  <p style="color: #9ca3af; font-size: 12px; margin: 0;">SCRIPE Platform · Enterprise Sales</p>
                </div>
              </div>
            </body>
            </html>
            """;
    }

    private const int MaxMessageLength = 2000;

    private static string BuildSalesTeamAlertEmail(PlatformLead lead)
    {
        // security: encode all user-supplied values; cap free-text message length
        var safeName = WebUtility.HtmlEncode(lead.ContactName);
        var safeCompany = WebUtility.HtmlEncode(lead.CompanyName);
        var safeEdition = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(lead.EditionKey) ? "Not specified" : lead.EditionKey);
        var safeTeam = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(lead.TeamSize) ? "Not specified" : lead.TeamSize);
        var safePriority = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(lead.PrimaryPriority) ? "Not specified" : lead.PrimaryPriority);
        var safeBusiness = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(lead.BusinessType) ? "Not specified" : lead.BusinessType);
        var safePhone = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(lead.Phone) ? "—" : lead.Phone);

        // security: encode email separately — used in both href and link text
        var safeEmailDisplay = WebUtility.HtmlEncode(lead.Email);
        // security: uri-encode the mailto href so injected characters can't break out of the attribute
        var safeEmailHref = Uri.EscapeDataString(lead.Email);

        // security: truncate + encode free-text message to prevent oversized or injected content
        string messageDisplay;
        if (string.IsNullOrWhiteSpace(lead.Message))
        {
            messageDisplay = "<em>No message provided</em>";
        }
        else
        {
            var raw = lead.Message.Length > MaxMessageLength
                ? lead.Message[..MaxMessageLength] + "…"
                : lead.Message;
            messageDisplay = WebUtility.HtmlEncode(raw);
        }

        var submittedAt = WebUtility.HtmlEncode(lead.RequestedAt.ToString("dddd, MMMM d yyyy 'at' HH:mm UTC"));

        return $"""
            <!DOCTYPE html>
            <html lang="en">
            <head><meta charset="UTF-8"><meta name="viewport" content="width=device-width, initial-scale=1.0"></head>
            <body style="font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, Arial, sans-serif; background: #0f172a; padding: 0; margin: 0;">
              <div style="max-width: 640px; margin: 0 auto; padding: 40px 20px;">
                <div style="background: linear-gradient(135deg, #f59e0b 0%, #d97706 50%, #b45309 100%); border-radius: 16px 16px 0 0; padding: 32px; text-align: center;">
                  <h1 style="color: #ffffff; font-size: 22px; font-weight: 700; margin: 0 0 6px;">&#128276; New Sales Lead</h1>
                  <p style="color: rgba(255,255,255,0.92); font-size: 14px; margin: 0;">Submitted {submittedAt}</p>
                </div>
                <div style="background: #ffffff; padding: 32px; border-left: 1px solid #e5e7eb; border-right: 1px solid #e5e7eb;">

                  <table style="width: 100%; border-collapse: collapse; margin-bottom: 24px;">
                    <tr style="background: #f8fafc;">
                      <td style="padding: 12px 16px; color: #6b7280; font-size: 13px; font-weight: 600; width: 40%; border-bottom: 1px solid #e5e7eb;">Contact Name</td>
                      <td style="padding: 12px 16px; color: #111827; font-size: 14px; font-weight: 600; border-bottom: 1px solid #e5e7eb;">{safeName}</td>
                    </tr>
                    <tr>
                      <td style="padding: 12px 16px; color: #6b7280; font-size: 13px; font-weight: 600; border-bottom: 1px solid #e5e7eb;">Company</td>
                      <td style="padding: 12px 16px; color: #111827; font-size: 14px; font-weight: 600; border-bottom: 1px solid #e5e7eb;">{safeCompany}</td>
                    </tr>
                    <tr style="background: #f8fafc;">
                      <td style="padding: 12px 16px; color: #6b7280; font-size: 13px; font-weight: 600; border-bottom: 1px solid #e5e7eb;">Email</td>
                      <td style="padding: 12px 16px; border-bottom: 1px solid #e5e7eb;"><a href="mailto:{safeEmailHref}" style="color: #4f46e5; font-size: 14px;">{safeEmailDisplay}</a></td>
                    </tr>
                    <tr>
                      <td style="padding: 12px 16px; color: #6b7280; font-size: 13px; font-weight: 600; border-bottom: 1px solid #e5e7eb;">Phone</td>
                      <td style="padding: 12px 16px; color: #374151; font-size: 14px; border-bottom: 1px solid #e5e7eb;">{safePhone}</td>
                    </tr>
                    <tr style="background: #f8fafc;">
                      <td style="padding: 12px 16px; color: #6b7280; font-size: 13px; font-weight: 600; border-bottom: 1px solid #e5e7eb;">Interested Plan</td>
                      <td style="padding: 12px 16px; border-bottom: 1px solid #e5e7eb;"><span style="background: #ede9fe; color: #5b21b6; padding: 2px 10px; border-radius: 9999px; font-size: 13px; font-weight: 600;">{safeEdition}</span></td>
                    </tr>
                    <tr>
                      <td style="padding: 12px 16px; color: #6b7280; font-size: 13px; font-weight: 600; border-bottom: 1px solid #e5e7eb;">Team Size</td>
                      <td style="padding: 12px 16px; color: #374151; font-size: 14px; border-bottom: 1px solid #e5e7eb;">{safeTeam}</td>
                    </tr>
                    <tr style="background: #f8fafc;">
                      <td style="padding: 12px 16px; color: #6b7280; font-size: 13px; font-weight: 600; border-bottom: 1px solid #e5e7eb;">Business Type</td>
                      <td style="padding: 12px 16px; color: #374151; font-size: 14px; border-bottom: 1px solid #e5e7eb;">{safeBusiness}</td>
                    </tr>
                    <tr>
                      <td style="padding: 12px 16px; color: #6b7280; font-size: 13px; font-weight: 600; border-bottom: 1px solid #e5e7eb;">Primary Priority</td>
                      <td style="padding: 12px 16px; color: #374151; font-size: 14px; border-bottom: 1px solid #e5e7eb;">{safePriority}</td>
                    </tr>
                  </table>

                  <div style="background: #fefce8; border: 1px solid #fde68a; border-left: 4px solid #f59e0b; border-radius: 8px; padding: 16px 20px; margin-bottom: 16px;">
                    <p style="color: #78350f; font-size: 13px; font-weight: 600; margin: 0 0 6px;">Message from prospect:</p>
                    <p style="color: #374151; font-size: 14px; line-height: 1.6; margin: 0; white-space: pre-wrap;">{messageDisplay}</p>
                  </div>

                  <p style="color: #6b7280; font-size: 12px; margin: 0;">
                    &#9889; Follow up within 1 business day for best conversion rates. Reply-to is set to the prospect&#8217;s email.
                  </p>
                </div>
                <div style="background: #f8fafc; border: 1px solid #e5e7eb; border-top: none; border-radius: 0 0 16px 16px; padding: 16px 32px; text-align: center;">
                  <p style="color: #9ca3af; font-size: 12px; margin: 0;">SCRIPE CRM · Internal Sales Alert · Do not forward</p>
                </div>
              </div>
            </body>
            </html>
            """;
    }
}
