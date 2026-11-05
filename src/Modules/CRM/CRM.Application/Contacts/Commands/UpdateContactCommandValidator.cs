using FluentValidation;

namespace CRM.Application.Contacts.Commands;

/// <summary>
/// FluentValidation validator for <see cref="UpdateContactCommand"/>.
/// </summary>
public sealed class UpdateContactCommandValidator : AbstractValidator<UpdateContactCommand>
{
    public UpdateContactCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty()
            .WithMessage("A valid contact ID is required.");

        RuleFor(x => x.JobTitleSnapshot)
            .MaximumLength(100)
            .WithMessage("Job title cannot exceed 100 characters.");

        RuleFor(x => x.DepartmentName)
            .MaximumLength(100)
            .WithMessage("Department name cannot exceed 100 characters.");

        RuleFor(x => x.CommercialNotes)
            .MaximumLength(2000)
            .WithMessage("Commercial notes cannot exceed 2000 characters.");

        RuleFor(x => x.IdempotencyKey)
            .MaximumLength(255)
            .WithMessage("IdempotencyKey cannot exceed 255 characters.")
            .When(x => !string.IsNullOrEmpty(x.IdempotencyKey));
    }
}
