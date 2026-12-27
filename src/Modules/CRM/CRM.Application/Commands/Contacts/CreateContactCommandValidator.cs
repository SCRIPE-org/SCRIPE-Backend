using FluentValidation;

namespace CRM.Application.Commands.Contacts;

/// <summary>
/// FluentValidation validator for <see cref="CreateContactCommand"/>.
/// </summary>
public sealed class CreateContactCommandValidator : AbstractValidator<CreateContactCommand>
{
    public CreateContactCommandValidator()
    {
        RuleFor(x => x.PersonContactId)
            .NotEmpty()
            .When(x => string.IsNullOrWhiteSpace(x.FullNameEn))
            .WithMessage("A Contact full name or existing Contact selection is required.");

        RuleFor(x => x.FullNameEn)
            .MaximumLength(200)
            .WithMessage("Contact full name cannot exceed 200 characters.");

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
            .NotEmpty()
            .WithMessage("Idempotency-Key header is required.")
            .Length(8, 128)
            .WithMessage("Idempotency-Key must be between 8 and 128 characters.");
    }
}
