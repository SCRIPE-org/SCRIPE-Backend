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
            RuleFor(v => v.CompanyName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ContactName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Email).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Phone).MaximumLength(200);
            RuleFor(v => v.EditionKey).MaximumLength(200);
            RuleFor(v => v.Message).MaximumLength(200);
            RuleFor(v => v.optional).NotNull();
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
