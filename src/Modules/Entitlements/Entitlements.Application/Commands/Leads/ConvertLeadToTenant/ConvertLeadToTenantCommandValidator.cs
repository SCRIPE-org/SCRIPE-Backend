using FluentValidation;

namespace Entitlements.Application.Commands.Leads.ConvertLeadToTenant;

/// <summary>
/// Validator for ConvertLeadToTenantCommandValidator.
/// </summary>
public sealed class ConvertLeadToTenantCommandValidator : AbstractValidator<ConvertLeadToTenantCommand>
{
    public ConvertLeadToTenantCommandValidator()
    {
            RuleFor(v => v.LeadId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.(slug).NotNull();
        }
}
