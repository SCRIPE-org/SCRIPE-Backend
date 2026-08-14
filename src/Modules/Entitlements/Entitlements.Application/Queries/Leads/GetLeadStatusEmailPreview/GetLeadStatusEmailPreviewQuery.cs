using System.Net;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Emails;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using static Core.Application.Emails.ScripeEmailTheme;

namespace Entitlements.Application.Queries.Leads.GetLeadStatusEmailPreview;

/// <summary>
/// Returns a pre-populated branded HTML email template for a given status transition.
/// The admin can preview, edit the subject/body, and optionally send it when changing status.
/// </summary>
public sealed record GetLeadStatusEmailPreviewQuery(
    /// <summary>Encrypted lead ID.</summary>
    string LeadId,

    /// <summary>The target status this email will accompany.</summary>
    LeadStatus TargetStatus
) : IQuery<Result<LeadStatusEmailPreviewResponse>>;

/// <summary>Preview response for a status-change email.</summary>
public sealed record LeadStatusEmailPreviewResponse(
    /// <summary>Pre-filled subject line (admin can override).</summary>
    string Subject,

    /// <summary>Pre-filled HTML body (admin can edit).</summary>
    string BodyHtml,

    /// <summary>Plain-text version (auto-generated from body).</summary>
    string BodyText,

    /// <summary>Template key for reference in the communication log.</summary>
    string TemplateKey,

    /// <summary>Recipient email address (read-only, from lead).</summary>
    string RecipientEmail,

    /// <summary>Recipient name (read-only, from lead).</summary>
    string RecipientName
);

/// <summary>Handler for GetLeadStatusEmailPreviewQuery.</summary>
public sealed class GetLeadStatusEmailPreviewQueryHandler
    : IRequestHandler<GetLeadStatusEmailPreviewQuery, Result<LeadStatusEmailPreviewResponse>>
{
    private readonly IPlatformLeadRepository _leadRepository;
    private readonly IIdEncryptionService _idEncryption;

    public GetLeadStatusEmailPreviewQueryHandler(
        IPlatformLeadRepository leadRepository,
        IIdEncryptionService idEncryption)
    {
        _leadRepository = leadRepository;
        _idEncryption = idEncryption;
    }

    public async Task<Result<LeadStatusEmailPreviewResponse>> Handle(
        GetLeadStatusEmailPreviewQuery request,
        CancellationToken ct)
    {
        var decryptedLeadId = _idEncryption.TryDecrypt(request.LeadId);
        if (decryptedLeadId is null || decryptedLeadId == Guid.Empty)
            return Error.Validation("invalid_lead_id", "Invalid lead ID.");
        var leadId = decryptedLeadId.Value;

        var lead = await _leadRepository.GetByIdAsync(leadId, ct);
        if (lead is null)
            return Error.NotFound("lead_not_found", "Lead not found.");

        var (subject, bodyHtml) = GenerateTemplate(lead, request.TargetStatus);
        var templateKey = $"lead-status-{request.TargetStatus.ToString().ToLowerInvariant()}";

        // Strip HTML tags for plain-text fallback
        var bodyText = System.Text.RegularExpressions.Regex
            .Replace(bodyHtml, "<[^>]+>", " ")
            .Replace("  ", " ")
            .Trim();

        return new LeadStatusEmailPreviewResponse(
            Subject: subject,
            BodyHtml: bodyHtml,
            BodyText: bodyText,
            TemplateKey: templateKey,
            RecipientEmail: lead.Email,
            RecipientName: lead.ContactName
        );
    }

    // ── Template Generation ────────────────────────────────────────────────────

    private static (string Subject, string BodyHtml) GenerateTemplate(
        PlatformLead lead,
        LeadStatus targetStatus)
    {
        return targetStatus switch
        {
            LeadStatus.Contacted => GenerateContactedTemplate(lead),
            LeadStatus.Qualified => GenerateQualifiedTemplate(lead),
            LeadStatus.Converted => GenerateConvertedTemplate(lead),
            LeadStatus.Closed => GenerateClosedTemplate(lead),
            _ => GenerateGenericTemplate(lead, targetStatus.ToString()),
        };
    }

    private static (string, string) GenerateContactedTemplate(PlatformLead lead)
    {
        var subject = $"We received your inquiry — {lead.CompanyName}";
        var contentHtml = $"""
            <p style="margin:0 0 16px 0;">Hi {Html(lead.ContactName)},</p>
            <p style="margin:0 0 16px 0;">
                Thank you for your interest! One of our team members has reviewed your inquiry
                and will be in touch shortly to discuss how we can best support
                <strong>{Html(lead.CompanyName)}</strong>.
            </p>
            <p style="margin:0 0 16px 0;">
                In the meantime, feel free to explore our documentation or reach out if you have
                any immediate questions.
            </p>
            <p style="margin:0 0 16px 0;">
                Looking forward to connecting!
            </p>
            <p style="margin:0;">Warm regards,<br/>The Sales Team</p>
            """;

        return (subject, contentHtml);
    }

    private static (string, string) GenerateQualifiedTemplate(PlatformLead lead)
    {
        var subject = $"Great news — your inquiry has been qualified";
        var contentHtml = $"""
            <p style="margin:0 0 16px 0;">Hi {Html(lead.ContactName)},</p>
            <p style="margin:0 0 16px 0;">
                We've reviewed your requirements in detail and we're confident we have the right
                solution for <strong>{Html(lead.CompanyName)}</strong>.
            </p>
            <p style="margin:0 0 16px 0;">
                Our team is preparing a tailored proposal for you. We'll be reaching out soon
                to schedule a demo and walk you through everything.
            </p>
            <p style="margin:0 0 16px 0;">
                We're looking forward to working together!
            </p>
            <p style="margin:0;">Best regards,<br/>The Sales Team</p>
            """;

        return (subject, contentHtml);
    }

    private static (string, string) GenerateConvertedTemplate(PlatformLead lead)
    {
        var subject = $"Welcome aboard, {lead.CompanyName}!";
        var contentHtml = $"""
            <p style="margin:0 0 16px 0;">Hi {Html(lead.ContactName)},</p>
            <p style="margin:0 0 16px 0;">
                We're thrilled to officially welcome <strong>{Html(lead.CompanyName)}</strong> to our platform!
            </p>
            <p style="margin:0 0 16px 0;">
                Your account has been set up and is ready to go. You should receive a separate
                email with your account setup link to get started.
            </p>
            <p style="margin:0 0 16px 0;">
                If you have any questions during onboarding, our support team is here to help.
            </p>
            <p style="margin:0;">Welcome to the team!<br/>The Sales Team</p>
            """;

        return (subject, contentHtml);
    }

    private static (string, string) GenerateClosedTemplate(PlatformLead lead)
    {
        var subject = $"Following up on your inquiry — {lead.CompanyName}";
        var contentHtml = $"""
            <p style="margin:0 0 16px 0;">Hi {Html(lead.ContactName)},</p>
            <p style="margin:0 0 16px 0;">
                We wanted to follow up on your inquiry regarding <strong>{Html(lead.CompanyName)}</strong>.
                At this time, we've updated your inquiry status in our system.
            </p>
            <p style="margin:0 0 16px 0;">
                Should your needs change in the future or if you'd like to explore our solutions again,
                please don't hesitate to reach out — we'd love to assist.
            </p>
            <p style="margin:0 0 16px 0;">
                Thank you for considering us!
            </p>
            <p style="margin:0;">Best regards,<br/>The Sales Team</p>
            """;

        return (subject, contentHtml);
    }

    private static (string, string) GenerateGenericTemplate(PlatformLead lead, string statusName)
    {
        var subject = $"An update on your inquiry — {lead.CompanyName}";
        var contentHtml = $"""
            <p style="margin:0 0 16px 0;">Hi {Html(lead.ContactName)},</p>
            <p style="margin:0 0 16px 0;">
                We wanted to provide an update regarding your inquiry from <strong>{Html(lead.CompanyName)}</strong>.
                Your status has been updated to <strong>{Html(statusName)}</strong>.
            </p>
            <p style="margin:0 0 16px 0;">
                Our team will be in touch with more details shortly.
            </p>
            <p style="margin:0;">Best regards,<br/>The Sales Team</p>
            """;

        return (subject, contentHtml);
    }

    private static string Html(string? value) =>
        WebUtility.HtmlEncode(value ?? string.Empty) ?? string.Empty;
}
