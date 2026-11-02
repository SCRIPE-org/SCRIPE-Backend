using FluentValidation;

namespace CRM.Application.Leads.Commands.SubmitContactSalesLead;

/// <summary>
/// Validator for SubmitContactSalesLeadCommand.
/// </summary>
public sealed class SubmitContactSalesLeadCommandValidator : AbstractValidator<SubmitContactSalesLeadCommand>
{
    private static readonly HashSet<string> DisposableEmailDomains = new(StringComparer.OrdinalIgnoreCase)
    {
        "10minutemail.com",
        "guerrillamail.com",
        "mailinator.com",
        "tempmail.com",
    };

    public SubmitContactSalesLeadCommandValidator()
    {
        RuleFor(v => v.CompanyName).NotEmpty().MaximumLength(200);
        RuleFor(v => v.ContactName).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Email)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(200)
            .Must(UsesAllowedEmailDomain)
            .WithMessage("Disposable email domains are not accepted.");
        RuleFor(v => v.Phone).MaximumLength(50).When(v => v.Phone != null);
        RuleFor(v => v.EditionKey).MaximumLength(100).When(v => v.EditionKey != null);
        RuleFor(v => v.Message).MaximumLength(4000).When(v => v.Message != null);
        RuleFor(v => v.BusinessType).MaximumLength(100).When(v => v.BusinessType != null);
        RuleFor(v => v.TeamSize).MaximumLength(50).When(v => v.TeamSize != null);
        RuleFor(v => v.PrimaryPriority).MaximumLength(100).When(v => v.PrimaryPriority != null);
    }

    private static bool UsesAllowedEmailDomain(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return false;
        }

        var separator = email.LastIndexOf('@');
        if (separator <= 0 || separator == email.Length - 1)
        {
            return false;
        }

        return !DisposableEmailDomains.Contains(email[(separator + 1)..].TrimEnd('.'));
    }
}
