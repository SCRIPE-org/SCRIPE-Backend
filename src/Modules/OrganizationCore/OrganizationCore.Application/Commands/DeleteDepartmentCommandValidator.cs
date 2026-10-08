using FluentValidation;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Validator for DeleteDepartmentCommand.
/// </summary>
public sealed class DeleteDepartmentCommandValidator : AbstractValidator<DeleteDepartmentCommand>
{
    public DeleteDepartmentCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}
