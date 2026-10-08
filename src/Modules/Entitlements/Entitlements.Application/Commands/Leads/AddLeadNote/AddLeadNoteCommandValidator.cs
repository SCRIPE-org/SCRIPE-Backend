using FluentValidation;

namespace Entitlements.Application.Commands.Leads.AddLeadNote;

/// <summary>
/// Validator for AddLeadNoteCommandValidator.
/// </summary>
public sealed class AddLeadNoteCommandValidator : AbstractValidator<AddLeadNoteCommand>
{
    public AddLeadNoteCommandValidator()
    {
            RuleFor(v => v.LeadId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Note).NotEmpty().MaximumLength(200);
        }
}
