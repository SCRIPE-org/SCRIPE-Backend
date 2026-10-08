using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for CreateStaffMemberCommand.
/// </summary>
public sealed class CreateStaffMemberCommandValidator : AbstractValidator<CreateStaffMemberCommand>
{
    public CreateStaffMemberCommandValidator()
    {
            RuleFor(v => v.FirstName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.LastName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Email).MaximumLength(200).When(v => v.Email != null);
            RuleFor(v => v.JobTitle).MaximumLength(200).When(v => v.JobTitle != null);
    }
}
