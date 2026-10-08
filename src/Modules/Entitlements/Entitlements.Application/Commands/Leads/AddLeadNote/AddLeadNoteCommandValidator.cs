using FluentValidation;

namespace Entitlements.Application.Commands.Leads.AddLeadNote;

/// <summary>
/// Validator for AddLeadNoteCommand.
/// </summary>
public sealed class AddLeadNoteCommandValidator : AbstractValidator<AddLeadNoteCommand>
{
    public AddLeadNoteCommandValidator()
    {
            RuleFor(v => v.LeadId).NotEmpty();
            RuleFor(v => v.Note).NotEmpty().MaximumLength(200);
    }
}
