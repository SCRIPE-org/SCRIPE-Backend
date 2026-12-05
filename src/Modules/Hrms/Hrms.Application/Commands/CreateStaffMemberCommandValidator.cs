using Core.Domain.Utilities;
using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for CreateStaffMemberCommand.
/// </summary>
public sealed class CreateStaffMemberCommandValidator : AbstractValidator<CreateStaffMemberCommand>
{
    public CreateStaffMemberCommandValidator()
    {
        RuleFor(v => v.FullName).MaximumLength(300);
        RuleFor(v => v.FirstName).MaximumLength(200);
        RuleFor(v => v.LastName).MaximumLength(200);
        RuleFor(v => v)
            .Must(v =>
                !string.IsNullOrWhiteSpace(v.FullName)
                || (
                    !string.IsNullOrWhiteSpace(v.FirstName)
                    && !string.IsNullOrWhiteSpace(v.LastName)
                )
            )
            .WithMessage("Full Legal Name is required.");
        RuleFor(v => v.Email)
            .EmailAddress()
            .MaximumLength(200)
            .When(v => !string.IsNullOrEmpty(v.Email));
        RuleFor(v => v.Phone)
            .MaximumLength(50)
            .Must(phone => EgyptPhoneAndNationalIdValidator.IsValidPhone(phone))
            .WithMessage(
                "Invalid phone number. Egyptian mobiles must be 11 digits starting with 010, 011, 012, or 015 (or +201...); international numbers must use a valid country code."
            )
            .When(v => !string.IsNullOrEmpty(v.Phone));
        RuleFor(v => v.JobTitle).MaximumLength(200).When(v => !string.IsNullOrEmpty(v.JobTitle));
        RuleFor(v => v.EmployeeCode)
            .Matches(@"^[A-Za-z0-9\-_]{3,30}$")
            .WithMessage(
                "Employee Code must be 3-30 alphanumeric characters, dashes, or underscores."
            )
            .When(v => !string.IsNullOrEmpty(v.EmployeeCode));
    }
}
