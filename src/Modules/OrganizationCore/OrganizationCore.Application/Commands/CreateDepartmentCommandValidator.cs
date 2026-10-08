using FluentValidation;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Validator for CreateDepartmentCommandValidator.
/// </summary>
public sealed class CreateDepartmentCommandValidator : AbstractValidator<CreateDepartmentCommand>
{
    public CreateDepartmentCommandValidator()
    {
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.BranchId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ParentDepartmentId).MaximumLength(200);
        }
}
