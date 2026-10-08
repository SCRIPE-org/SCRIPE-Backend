using FluentValidation;

namespace Entitlements.Application.Commands.Leads.UpdateLeadStatus;

/// <summary>
/// Validator for UpdateLeadStatusCommand.
/// </summary>
public sealed class UpdateLeadStatusCommandValidator : AbstractValidator<UpdateLeadStatusCommand>
{
    public UpdateLeadStatusCommandValidator()
    {
            RuleFor(v => v.LeadId).NotEmpty();
            RuleFor(v => v.Notes).MaximumLength(2000).When(v => v.Notes != null);
            RuleFor(v => v.EmailSubjectOverride).MaximumLength(200).When(v => v.EmailSubjectOverride != null);
            RuleFor(v => v.EmailBodyOverride).MaximumLength(200).When(v => v.EmailBodyOverride != null);
    }
}
