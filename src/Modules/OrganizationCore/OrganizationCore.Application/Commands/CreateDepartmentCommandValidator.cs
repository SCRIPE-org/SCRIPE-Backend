using FluentValidation;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Validator for CreateDepartmentCommand.
/// </summary>
public sealed class CreateDepartmentCommandValidator : AbstractValidator<CreateDepartmentCommand>
{
    public CreateDepartmentCommandValidator()
    {
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.BranchId).NotEmpty();
    }
}
