using FluentValidation;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Validator for UpdateDepartmentCommand.
/// </summary>
public sealed class UpdateDepartmentCommandValidator : AbstractValidator<UpdateDepartmentCommand>
{
    public UpdateDepartmentCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.BranchId).NotEmpty();
    }
}
