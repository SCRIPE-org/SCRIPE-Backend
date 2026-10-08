using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for CreateStaffMemberCommandValidator.
/// </summary>
public sealed class CreateStaffMemberCommandValidator : AbstractValidator<CreateStaffMemberCommand>
{
    public CreateStaffMemberCommandValidator()
    {
            RuleFor(v => v.IdentityUserId).MaximumLength(200);
            RuleFor(v => v.FirstName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.LastName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Email).MaximumLength(200);
            RuleFor(v => v.JobTitle).MaximumLength(200);
            RuleFor(v => v.IsActive).NotNull();
        }
}
