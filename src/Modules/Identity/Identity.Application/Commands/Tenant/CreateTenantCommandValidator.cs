using Core.Application.Localization;
using FluentValidation;

namespace Identity.Application.Commands.Tenant;

public class CreateTenantCommandValidator : AbstractValidator<CreateTenantCommand>
{
    public CreateTenantCommandValidator(ILocalizer l)
    {
        RuleFor(v => v.Name)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.tenantName"] }])
            .MaximumLength(200)
            .WithMessage(
                l["validation.maxLength", new { field = l["fields.tenantName"], max = 200 }]
            );

        RuleFor(v => v.Code)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.tenantCode"] }])
            .MaximumLength(50)
            .WithMessage(
                l["validation.maxLength", new { field = l["fields.tenantCode"], max = 50 }]
            )
            .Matches("^[a-zA-Z0-9_-]+$")
            .WithMessage(
                l["validation.alphanumericDashUnderscore", new { field = l["fields.tenantCode"] }]
            );
    }
}
