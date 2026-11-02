using FluentValidation;

namespace CRM.Application.Contacts.Commands;

public sealed class CreateContactCommandValidator : AbstractValidator<CreateContactCommand>
{
    public CreateContactCommandValidator()
    {
        RuleFor(x => x.PersonPartyId)
            .NotEmpty()
            .WithMessage("A valid PartyKernel Person reference is required.");

        RuleFor(x => x.JobTitleSnapshot)
            .MaximumLength(100)
            .WithMessage("Job title cannot exceed 100 characters.");

        RuleFor(x => x.DepartmentName)
            .MaximumLength(100)
            .WithMessage("Department name cannot exceed 100 characters.");

        RuleFor(x => x.CommercialNotes)
            .MaximumLength(2000)
            .WithMessage("Commercial notes cannot exceed 2000 characters.");
    }
}
