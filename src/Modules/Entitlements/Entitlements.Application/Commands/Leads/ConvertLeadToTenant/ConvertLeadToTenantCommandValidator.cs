using FluentValidation;

namespace Entitlements.Application.Commands.Leads.ConvertLeadToTenant;

/// <summary>
/// Validator for ConvertLeadToTenantCommand.
/// </summary>
public sealed class ConvertLeadToTenantCommandValidator : AbstractValidator<ConvertLeadToTenantCommand>
{
    public ConvertLeadToTenantCommandValidator()
    {
            RuleFor(v => v.LeadId).NotEmpty();
    }
}
