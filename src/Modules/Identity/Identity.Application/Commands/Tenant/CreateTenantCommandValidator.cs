using Core.Application.Localization;
using FluentValidation;

namespace Identity.Application.Commands.Tenant;

public class CreateTenantCommandValidator : AbstractValidator<CreateTenantCommand>
{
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

        RuleFor(v => v.Code)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.tenantCode"] }])
            .MaximumLength(150)
            .WithMessage(
                l["validation.maxLength", new { field = l["fields.tenantCode"], max = 150 }]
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
    }
}
