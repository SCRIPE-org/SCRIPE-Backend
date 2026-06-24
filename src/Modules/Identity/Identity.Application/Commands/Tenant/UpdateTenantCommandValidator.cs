using Core.Application.Localization;
using FluentValidation;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Defines utility methods and parameters for the Update Tenant Command Validator component within the identity, billing, or system layers.
/// </summary>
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
