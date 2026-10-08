using FluentValidation;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Validator for UpdateTeamCommand.
/// </summary>
public sealed class UpdateTeamCommandValidator : AbstractValidator<UpdateTeamCommand>
{
    public UpdateTeamCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DepartmentId).NotEmpty();
    }
}
