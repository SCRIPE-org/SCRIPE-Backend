using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Emails;
using Entitlements.Application.Emails;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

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
/// <summary>
/// Represents the LeadStatusEmailPreviewResponse type.
/// </summary>
public sealed record LeadStatusEmailPreviewResponse(
    /// <summary>Pre-filled subject line (admin can override).</summary>
    string Subject,

    /// <summary>
    /// The full rendered document (DOCTYPE, head, inline stylesheet, hidden preheader) â€” for
    /// rendering an actual preview (e.g. in an iframe). NOT safe to tag-strip for an editable
    /// draft; use <see cref="BodyFragmentHtml"/> for that.
    /// </summary>
    string BodyHtml,

    /// <summary>
    /// The unwrapped message content only â€” no head/style/preheader. This is what an admin
    /// should see and edit in a plain-text/rich-text draft box; stripping tags from
    /// <see cref="BodyHtml"/> instead leaks the stylesheet and preheader as visible text.
    /// </summary>
    string BodyFragmentHtml,

    /// <summary>Plain-text version, generated from <see cref="BodyFragmentHtml"/>.</summary>
    string BodyText,

    /// <summary>Template key for reference in the communication log.</summary>
    string TemplateKey,

    /// <summary>Recipient email address (read-only, from lead).</summary>
    string RecipientEmail,

    /// <summary>Recipient name (read-only, from lead).</summary>
    string RecipientName
);

/// <summary>Handler for GetLeadStatusEmailPreviewQuery.</summary>
/// <summary>
/// Represents the GetLeadStatusEmailPreviewQueryHandler type.
/// </summary>
public sealed class GetLeadStatusEmailPreviewQueryHandler
    : IRequestHandler<GetLeadStatusEmailPreviewQuery, Result<LeadStatusEmailPreviewResponse>>
{
    private readonly IPlatformLeadRepository _leadRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ITenantUrlResolver _urlResolver;

    public GetLeadStatusEmailPreviewQueryHandler(
        IPlatformLeadRepository leadRepository,
        IIdEncryptionService idEncryption,
        ITenantUrlResolver urlResolver)
    {
        _leadRepository = leadRepository;
        _idEncryption = idEncryption;
        _urlResolver = urlResolver;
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

        // Same shared builder the real send uses, so the admin previews the actual email â€”
        // Page()-wrapped shell, logo, and all â€” not an unstyled fragment of it.
        var logoUrl = ScripeEmailTheme.LogoUrl(_urlResolver.GetPlatformUrl(string.Empty));

        // TODO: PlatformLead carries no language/locale field today, so rtl is hardcoded false
        // here rather than resolved per lead. Thread a real value through once one exists.
        var (subject, bodyFragmentHtml, bodyHtml) = LeadStatusEmailTemplates.Build(lead, request.TargetStatus, logoUrl, rtl: false);
        var templateKey = $"lead-status-{request.TargetStatus.ToString().ToLowerInvariant()}";

        // Strip HTML tags for plain-text fallback â€” from the fragment, never the full document,
        // or the inline stylesheet and hidden preheader leak into the plain-text draft as garbage.
        var bodyText = System.Text.RegularExpressions.Regex
            .Replace(bodyFragmentHtml, "<[^>]+>", " ")
            .Replace("  ", " ")
            .Trim();

        return new LeadStatusEmailPreviewResponse(
            Subject: subject,
            BodyHtml: bodyHtml,
            BodyFragmentHtml: bodyFragmentHtml,
            BodyText: bodyText,
            TemplateKey: templateKey,
            RecipientEmail: lead.Email,
            RecipientName: lead.ContactName
        );
    }
}
