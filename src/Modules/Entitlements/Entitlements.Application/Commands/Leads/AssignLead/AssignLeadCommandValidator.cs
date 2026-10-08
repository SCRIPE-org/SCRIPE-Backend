using FluentValidation;

namespace Entitlements.Application.Commands.Leads.AssignLead;

/// <summary>
/// Validator for AssignLeadCommandValidator.
/// </summary>
public sealed class AssignLeadCommandValidator : AbstractValidator<AssignLeadCommand>
{
    public AssignLeadCommandValidator()
    {
            RuleFor(v => v.LeadId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.assignment).NotNull();
        }
}
