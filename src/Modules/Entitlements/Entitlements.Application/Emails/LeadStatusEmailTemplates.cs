using Entitlements.Domain.Entities;
using static Core.Application.Emails.ScripeEmailTheme;

namespace Entitlements.Application.Emails;

/// <summary>
/// Single source of the lead-status-transition notification email — the content the lead
/// actually receives from <c>UpdateLeadStatusCommandHandler</c> and the content an admin sees
/// ahead of time from <c>GetLeadStatusEmailPreviewQuery</c> are the exact same
/// <see cref="ScripeEmailTheme.Page"/>-wrapped document, built once here.
/// </summary>
public static class LeadStatusEmailTemplates
{
    /// <summary>
    /// Builds the branded, Page()-wrapped subject/body pair for a lead's status transition, plus
    /// the unwrapped content fragment. A caller that needs an editable/plain-text-safe draft (the
    /// admin preview UI) must use <c>BodyFragmentHtml</c>, never <c>BodyHtml</c> — the latter is a
    /// full HTML document (DOCTYPE, head, inline stylesheet, hidden preheader) and a naive
    /// tag-strip over it leaks raw CSS text into a plain-text box instead of stripping it.
    /// </summary>
    /// <param name="rtl">Whether the lead's resolved locale renders right-to-left.</param>
    public static (string Subject, string BodyFragmentHtml, string BodyHtml) Build(
        PlatformLead lead,
        LeadStatus status,
        string? logoUrl,
        bool rtl = false)
    {
        return status switch
        {
            LeadStatus.Contacted => Contacted(lead, logoUrl, rtl),
            LeadStatus.Qualified => Qualified(lead, logoUrl, rtl),
            LeadStatus.Converted => Converted(lead, logoUrl, rtl),
            LeadStatus.Closed => Closed(lead, logoUrl, rtl),
            _ => Generic(lead, status.ToString(), logoUrl, rtl),
        };
    }

    private static (string, string, string) Contacted(PlatformLead lead, string? logoUrl, bool rtl)
    {
        var safeContact = H(lead.ContactName);
        var safeCompany = H(lead.CompanyName);

        var subject = $"We've received your inquiry — {lead.CompanyName}";
        var content = string.Concat(
            P($"Hi {safeContact},", rtl),
            P($"Thank you for reaching out to us about {Strong(safeCompany)}. We've received your inquiry, and a member of our sales team will be in touch with you shortly.", rtl),
            P("In the meantime, feel free to reply to this email if you have any questions.", rtl),
            P("Best regards,<br/>The Sales Team", rtl));

        var bodyHtml = Page(
            title: H(subject),
            tagline: "We've got your message",
            contentHtml: content,
            logoUrl: logoUrl,
            rtl: rtl,
            preheader: $"We received your inquiry from {safeCompany}.");

        return (subject, content, bodyHtml);
    }

    private static (string, string, string) Qualified(PlatformLead lead, string? logoUrl, bool rtl)
    {
        var safeContact = H(lead.ContactName);
        var safeCompany = H(lead.CompanyName);

        var subject = $"Next steps for {lead.CompanyName}";
        var content = string.Concat(
            P($"Hi {safeContact},", rtl),
            P($"Great news! We've reviewed your inquiry from {Strong(safeCompany)} and qualified your account for the next phase of our onboarding process.", rtl),
            P("A dedicated account representative will reach out soon to discuss your requirements in detail and walk you through the best solution for your needs.", rtl),
            P("Best regards,<br/>The Sales Team", rtl));

        var bodyHtml = Page(
            title: H(subject),
            tagline: "You've been qualified",
            contentHtml: content,
            logoUrl: logoUrl,
            rtl: rtl,
            preheader: $"Great news for {safeCompany} — you've been qualified.");

        return (subject, content, bodyHtml);
    }

    private static (string, string, string) Converted(PlatformLead lead, string? logoUrl, bool rtl)
    {
        var safeContact = H(lead.ContactName);
        var safeCompany = H(lead.CompanyName);

        var subject = $"Welcome aboard, {lead.CompanyName}!";
        var content = string.Concat(
            P($"Hi {safeContact},", rtl),
            P($"We're thrilled to officially welcome {Strong(safeCompany)} to our platform!", rtl),
            P("Your account has been set up and is ready to go. You should receive a separate email with your account setup link to get started.", rtl),
            P("If you have any questions during onboarding, our support team is here to help.", rtl),
            P("Welcome to the team!<br/>The Sales Team", rtl));

        var bodyHtml = Page(
            title: H(subject),
            tagline: "Your account is ready — let's get started",
            contentHtml: content,
            logoUrl: logoUrl,
            rtl: rtl,
            preheader: $"Welcome {safeContact}! Your {safeCompany} account is live and ready.");

        return (subject, content, bodyHtml);
    }

    private static (string, string, string) Closed(PlatformLead lead, string? logoUrl, bool rtl)
    {
        var safeContact = H(lead.ContactName);
        var safeCompany = H(lead.CompanyName);

        var subject = $"An update on your inquiry — {lead.CompanyName}";
        var content = string.Concat(
            P($"Hi {safeContact},", rtl),
            P($"Thank you for your interest in our platform. After careful consideration, we're closing the inquiry from {Strong(safeCompany)} at this time.", rtl),
            P("We appreciate you taking the time to connect with us and would love to hear from you again in the future if your needs change.", rtl),
            P("Best regards,<br/>The Sales Team", rtl));

        var bodyHtml = Page(
            title: H(subject),
            tagline: "An update from our team",
            contentHtml: content,
            logoUrl: logoUrl,
            rtl: rtl,
            preheader: $"Update on your inquiry from {safeCompany}.");

        return (subject, content, bodyHtml);
    }

    private static (string, string, string) Generic(PlatformLead lead, string statusName, string? logoUrl, bool rtl)
    {
        var safeContact = H(lead.ContactName);
        var safeCompany = H(lead.CompanyName);
        var safeStatus = H(statusName);

        var subject = $"An update on your inquiry — {lead.CompanyName}";
        var content = string.Concat(
            P($"Hi {safeContact},", rtl),
            P($"We wanted to provide an update regarding your inquiry from {Strong(safeCompany)}. Your status has been updated to {Strong(safeStatus)}.", rtl),
            P("Our team will be in touch with more details shortly.", rtl),
            P("Best regards,<br/>The Sales Team", rtl));

        var bodyHtml = Page(
            title: H(subject),
            tagline: "An update from our team",
            contentHtml: content,
            logoUrl: logoUrl,
            rtl: rtl,
            preheader: $"Status update for {safeCompany}: {safeStatus}.");

        return (subject, content, bodyHtml);
    }
}
