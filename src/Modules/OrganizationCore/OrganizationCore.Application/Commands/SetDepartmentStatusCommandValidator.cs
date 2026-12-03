using FluentValidation;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Validator for SetDepartmentStatusCommand.
/// </summary>
public sealed class SetDepartmentStatusCommandValidator
    : AbstractValidator<SetDepartmentStatusCommand>
{
    public SetDepartmentStatusCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}
