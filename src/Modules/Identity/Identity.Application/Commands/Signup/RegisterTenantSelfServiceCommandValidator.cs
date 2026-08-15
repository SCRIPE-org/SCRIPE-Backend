using FluentValidation;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// FluentValidation rules for RegisterTenantSelfServiceCommand.
/// Enforces security-policy.md parameters and auth-flow.md validation rules.
/// </summary>
public sealed class RegisterTenantSelfServiceCommandValidator
    : AbstractValidator<RegisterTenantSelfServiceCommand>
{
    // Reserved subdomains that cannot be used for tenant registration
    private static readonly HashSet<string> ReservedSubdomains = new(StringComparer.OrdinalIgnoreCase)
    {
        "www", "api", "admin", "app", "mail", "support", "help", "docs", "status",
        "blog", "cdn", "ftp", "staging", "dev", "test", "demo", "login", "auth",
        "dashboard", "billing", "payments", "signup", "register", "account",
        "oauth", "sso", "saml", "callback", "webhook", "ws", "wss",
        "static", "assets", "media", "img", "images", "css", "js",
        "config", "settings", "system", "internal", "platform", "root",
        "scripe", "enterprise", "team", "org", "company", "workspace",
    };

    // Disposable email domains to block (top domains — server-side also validates)
    private static readonly HashSet<string> DisposableEmailDomains = new(StringComparer.OrdinalIgnoreCase)
    {
        "mailinator.com", "guerrillamail.com", "tempmail.com", "throwaway.email",
        "yopmail.com", "10minutemail.com", "trashmail.com", "sharklasers.com",
        "guerrillamailblock.com", "grr.la", "dispostable.com", "maildrop.cc",
    };

    public RegisterTenantSelfServiceCommandValidator()
    {
        // ── Edition (Step 1) ──
        // Required server-side: the self-service saga only calls Entitlements'
        // AssignEditionSelfServiceCommand when EditionId is present (see
        // RegisterSelfServiceSagaCommandHandler). That command is what publishes
        // SubscriptionChangedEvent, which SubscriptionChangedEventHandler uses to grant the
        // tenant's Super Admin role its permissions. Without an EditionId the role is created
        // and stays at 0 permissions forever — a fully provisioned tenant/admin/JWT with no
        // way to do anything and no in-product recovery path. Reject the request up front
        // instead of provisioning a dead-end tenant.
        RuleFor(x => x.EditionId)
            .NotEmpty().WithMessage("A plan must be selected to complete signup.");

        // ── Full Name ──
        RuleFor(x => x.FullName)
            .NotEmpty().WithMessage("Full name is required.")
            .MinimumLength(2).WithMessage("Name must be at least 2 characters.")
            .MaximumLength(100).WithMessage("Name must not exceed 100 characters.")
            .Matches(@"^[\p{L}\p{M}' \-\.]+$").WithMessage("Name contains invalid characters.");

        // ── Email ──
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Email is required.")
            .EmailAddress().WithMessage("Enter a valid email address.")
            .MaximumLength(256).WithMessage("Email must not exceed 256 characters.")
            .Must(email => !IsDisposableEmail(email)).WithMessage("Please use a work email address.");

        // ── Password (security-policy.md: min 12, hard floor 8, max 128, no truncation) ──
        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Password is required.")
            .MinimumLength(12).WithMessage("Password must be at least 12 characters.")
            .MaximumLength(128).WithMessage("Password must not exceed 128 characters.");

        // ── Accept Terms ──
        RuleFor(x => x.AcceptTerms)
            .Equal(true).WithMessage("You must accept the terms of service.");

        // ── Email Verification Token ──
        RuleFor(x => x.EmailVerificationToken)
            .NotEmpty().WithMessage("Email verification is required.");

        // ── Workspace Name ──
        RuleFor(x => x.WorkspaceName)
            .NotEmpty().WithMessage("Workspace name is required.")
            .MinimumLength(2).WithMessage("Workspace name must be at least 2 characters.")
            .MaximumLength(100).WithMessage("Workspace name must not exceed 100 characters.");

        // ── Subdomain (3–30 chars, lowercase alphanumeric + hyphens, no leading/trailing hyphens) ──
        RuleFor(x => x.Subdomain)
            .NotEmpty().WithMessage("Subdomain is required.")
            .MinimumLength(3).WithMessage("Subdomain must be at least 3 characters.")
            .MaximumLength(30).WithMessage("Subdomain must not exceed 30 characters.")
            .Matches(@"^[a-z0-9]([a-z0-9\-]*[a-z0-9])?$")
                .WithMessage("Subdomain can only contain lowercase letters, numbers, and hyphens (not at start/end).")
            .Must(subdomain => !subdomain.Contains("--"))
                .WithMessage("Subdomain cannot contain consecutive hyphens.")
            .Must(subdomain => !ReservedSubdomains.Contains(subdomain))
                .WithMessage("This subdomain is reserved. Please choose another.");

        // ── Username (optional, 3–30 chars, alphanumeric + underscores) ──
        RuleFor(x => x.Username)
            .MinimumLength(3).WithMessage("Username must be at least 3 characters.")
            .MaximumLength(30).WithMessage("Username must not exceed 30 characters.")
            .Matches(@"^[a-zA-Z0-9_]+$").WithMessage("Username can only contain letters, numbers, and underscores.")
            .When(x => !string.IsNullOrEmpty(x.Username));

        // ── Billing Cycle (optional, must be valid if provided) ──
        RuleFor(x => x.BillingCycle)
            .Must(cycle => cycle == null || cycle is "Monthly" or "Annual" or "Lifetime")
            .WithMessage("Billing cycle must be Monthly, Annual, or Lifetime.");

        // ── Currency (optional, ISO 4217 if provided) ──
        RuleFor(x => x.Currency)
            .Matches(@"^[A-Z]{3}$")
            .When(x => !string.IsNullOrEmpty(x.Currency))
            .WithMessage("Currency must be a valid 3-letter ISO 4217 code (e.g., USD, SAR).");

        // ── Default Locale (optional) ──
        RuleFor(x => x.DefaultLocale)
            .Must(locale => locale == null || locale is "en" or "ar")
            .WithMessage("Default locale must be 'en' or 'ar'.");

        // ── Timezone (optional, basic IANA check) ──
        RuleFor(x => x.Timezone)
            .MaximumLength(50)
            .When(x => !string.IsNullOrEmpty(x.Timezone))
            .WithMessage("Timezone must not exceed 50 characters.");

        // ── Region (optional) ──
        RuleFor(x => x.Region)
            .MaximumLength(50)
            .When(x => !string.IsNullOrEmpty(x.Region))
            .WithMessage("Region must not exceed 50 characters.");
    }

    private static bool IsDisposableEmail(string? email)
    {
        if (string.IsNullOrEmpty(email)) return false;
        var atIndex = email.LastIndexOf('@');
        if (atIndex < 0) return false;
        var domain = email[(atIndex + 1)..];
        return DisposableEmailDomains.Contains(domain);
    }
}
