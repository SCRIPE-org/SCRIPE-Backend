using Core.Application.Localization;
using FluentValidation;

namespace Identity.Application.Commands.Tenant;

public class UpdateTenantCommandValidator : AbstractValidator<UpdateTenantCommand>
{
    public UpdateTenantCommandValidator(ILocalizer l)
    {
        RuleFor(v => v.Name)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.tenantName"] }])
            .MaximumLength(100)
            .WithMessage(
                l["validation.maxLength", new { field = l["fields.tenantName"], max = 100 }]
            );
    }
}
