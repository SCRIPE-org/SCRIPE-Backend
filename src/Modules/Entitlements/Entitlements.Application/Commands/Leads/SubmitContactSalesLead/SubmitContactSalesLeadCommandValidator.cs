using FluentValidation;

namespace Entitlements.Application.Commands.Leads.SubmitContactSalesLead;

/// <summary>
/// FluentValidation rules for the public contact-sales lead form.
///
/// SECURITY: these are PUBLIC, AllowAnonymous inputs that get persisted and then
/// interpolated into HTML emails (prospect confirmation + internal sales alert).
/// The email builders already HtmlEncode every field, but unbounded inputs could still
/// inflate the email subject (which embeds CompanyName + ContactName) and the stored row.
/// This validator caps every field's length, enforces a real email address, and rejects
/// throwaway/disposable email domains — the same protection the signup flow applies.
/// </summary>
public sealed class SubmitContactSalesLeadCommandValidator
    : AbstractValidator<SubmitContactSalesLeadCommand>
{
    // Disposable email domains to block (top throwaway providers — mirrors the signup blocklist).
    private static readonly HashSet<string> DisposableEmailDomains = new(StringComparer.OrdinalIgnoreCase)
    {
        "mailinator.com", "guerrillamail.com", "tempmail.com", "throwaway.email",
        "yopmail.com", "10minutemail.com", "trashmail.com", "sharklasers.com",
        "guerrillamailblock.com", "grr.la", "dispostable.com", "maildrop.cc",
    };

    public SubmitContactSalesLeadCommandValidator()
    {
        // ── Company Name (lands in email subject + body) ──
        RuleFor(x => x.CompanyName)
            .NotEmpty().WithMessage("Company name is required.")
            .MaximumLength(200).WithMessage("Company name must not exceed 200 characters.");

        // ── Contact Name (lands in email subject + body) ──
        RuleFor(x => x.ContactName)
            .NotEmpty().WithMessage("Contact name is required.")
            .MaximumLength(100).WithMessage("Contact name must not exceed 100 characters.");

        // ── Email (used as mailto href + display in the sales alert) ──
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Email is required.")
            .EmailAddress().WithMessage("Enter a valid email address.")
            .MaximumLength(256).WithMessage("Email must not exceed 256 characters.")
            .Must(email => !IsDisposableEmail(email)).WithMessage("Please use a work email address.");

        // ── Phone (optional) ──
        RuleFor(x => x.Phone)
            .MaximumLength(40).WithMessage("Phone must not exceed 40 characters.")
            .When(x => !string.IsNullOrWhiteSpace(x.Phone));

        // ── Edition Key (optional slug) ──
        RuleFor(x => x.EditionKey)
            .MaximumLength(100).WithMessage("Edition key must not exceed 100 characters.")
            .When(x => !string.IsNullOrWhiteSpace(x.EditionKey));

        // ── Message (free text — also capped at render time in the email builder) ──
        RuleFor(x => x.Message)
            .MaximumLength(4000).WithMessage("Message must not exceed 4000 characters.")
            .When(x => !string.IsNullOrWhiteSpace(x.Message));

        // ── Discovery intelligence (optional CRM metadata) ──
        RuleFor(x => x.BusinessType)
            .MaximumLength(100).WithMessage("Business type must not exceed 100 characters.")
            .When(x => !string.IsNullOrWhiteSpace(x.BusinessType));

        RuleFor(x => x.TeamSize)
            .MaximumLength(50).WithMessage("Team size must not exceed 50 characters.")
            .When(x => !string.IsNullOrWhiteSpace(x.TeamSize));

        RuleFor(x => x.PrimaryPriority)
            .MaximumLength(100).WithMessage("Primary priority must not exceed 100 characters.")
            .When(x => !string.IsNullOrWhiteSpace(x.PrimaryPriority));
    }

    private static bool IsDisposableEmail(string? email)
    {
        if (string.IsNullOrEmpty(email)) return false;
        var atIndex = email.LastIndexOf('@');
        if (atIndex < 0 || atIndex >= email.Length - 1) return false;
        var domain = email[(atIndex + 1)..];
        return DisposableEmailDomains.Contains(domain);
    }
}
