using Core.Application.Localization;
using FluentValidation;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Defines utility methods and parameters for the Create Tenant Command Validator component within the identity, billing, or system layers.
/// </summary>
public class CreateTenantCommandValidator : AbstractValidator<CreateTenantCommand>
{
    // "_SUPER_ADMIN" is 12 chars; role code column max is 150 — keep 136 for the tenant code portion.
    private const int MaxCodeLength = 136;

    public CreateTenantCommandValidator(ILocalizer l)
    {
        // Step 1: Tenant Info
        RuleFor(v => v.Name)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.tenantName"] }])
            .MaximumLength(150)
            .WithMessage(
                l["validation.maxLength", new { field = l["fields.tenantName"], max = 150 }]
            );

        // GAP-L4 FIX: reduced from 150 to 136 — role code = "{code}_SUPER_ADMIN" (12 extra chars)
        RuleFor(v => v.Code)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.tenantCode"] }])
            .MaximumLength(MaxCodeLength)
            .WithMessage(
                l["validation.maxLength", new { field = l["fields.tenantCode"], max = MaxCodeLength }]
            )
            .Matches("^[a-zA-Z0-9_-]+$")
            .WithMessage(
                l["validation.alphanumericDashUnderscore", new { field = l["fields.tenantCode"] }]
            );

        // Step 2: Admin Setup
        RuleFor(v => v.AdminEmail)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.email"] }])
            .MaximumLength(200)
            .WithMessage(l["validation.maxLength", new { field = l["fields.email"], max = 200 }])
            .EmailAddress()
            .WithMessage(l["validation.invalidEmail"]);

        RuleFor(v => v.AdminUsername)
            .MaximumLength(50)
            .WithMessage(
                l["validation.maxLength", new { field = l["fields.username"], max = 50 }]
            )
            .Matches("^[a-zA-Z0-9_-]*$")
            .When(v => !string.IsNullOrEmpty(v.AdminUsername))
            .WithMessage(
                l[
                    "validation.alphanumericDashUnderscore",
                    new { field = l["fields.username"] }
                ]
            );

        RuleFor(v => v.AdminFirstName)
            .MaximumLength(100)
            .When(v => !string.IsNullOrEmpty(v.AdminFirstName))
            .WithMessage(
                l["validation.maxLength", new { field = l["fields.firstName"], max = 100 }]
            );

        RuleFor(v => v.AdminLastName)
            .MaximumLength(100)
            .When(v => !string.IsNullOrEmpty(v.AdminLastName))
            .WithMessage(
                l["validation.maxLength", new { field = l["fields.lastName"], max = 100 }]
            );

        RuleFor(v => v.AdminPhoneNumber)
            .MaximumLength(20)
            .When(v => !string.IsNullOrEmpty(v.AdminPhoneNumber))
            .WithMessage(
                l["validation.maxLength", new { field = l["fields.phoneNumber"], max = 20 }]
            );

        // Step 3: Edition & Billing
        // GAP-C2 FIX: Edition is REQUIRED — even for free tiers.
        // Permissions come exclusively from the edition's features via the SubscriptionChangedEvent bridge.
        RuleFor(v => v.EditionId)
            .NotEmpty()
            .WithMessage(
                "Edition is required. Every tenant must have a subscription plan — select the free edition if applicable."
            );
    }
}
