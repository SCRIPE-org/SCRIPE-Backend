using Core.Application.Emails;

namespace Communication.Infrastructure.Services;

/// <summary>
/// Service responsible for rendering transactional email templates using the SCRIPE email theme.
/// Decouples template rendering from email transport providers (Resend, SMTP, Dev).
/// </summary>
public interface IScripeEmailTemplateService
{
    /// <summary>
    /// Renders the specified template with the given data and returns the subject, HTML body, and plain-text fallback.
    /// </summary>
    (string Subject, string HtmlBody, string PlainTextBody) Render(
        string templateName,
        IDictionary<string, string> templateData,
        string? logoUrl = null
    );

    /// <summary>
    /// Converts an HTML email body into a clean plain-text alternative.
    /// </summary>
    string BuildPlainTextAlternative(string html);
}
