using FluentValidation;

namespace Entitlements.Application.Commands.Leads.AssignLead;

/// <summary>
/// Validator for AssignLeadCommand.
/// </summary>
public sealed class AssignLeadCommandValidator : AbstractValidator<AssignLeadCommand>
{
    public AssignLeadCommandValidator()
    {
            RuleFor(v => v.LeadId).NotEmpty();
    }
}
