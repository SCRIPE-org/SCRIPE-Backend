using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Leads.SendLeadEmail;

/// <summary>
/// Sends a branded email from a platform admin to a lead.
/// Renders the admin-written body through ScripeEmailTheme.Page() before sending.
/// Creates a LeadCommunicationLog audit record + LeadActivity(EmailSent) entry.
/// </summary>
public sealed record SendLeadEmailCommand(
    /// <summary>AES-encrypted lead ID (as returned by the API).</summary>
    string LeadId,

    /// <summary>Email subject line. Required, max 500 characters.</summary>
    string Subject,

    /// <summary>Admin-written HTML email body. Required, min 10 characters.</summary>
    string BodyHtml,

    /// <summary>Optional: audit trail template key (e.g. "initial-contact").</summary>
    string? TemplateKey = null
) : ICommand<Guid>; // Returns the created LeadCommunicationLog ID
