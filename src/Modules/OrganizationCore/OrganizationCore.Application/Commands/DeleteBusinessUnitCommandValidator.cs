using FluentValidation;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Validator for DeleteBusinessUnitCommand.
/// </summary>
public sealed class DeleteBusinessUnitCommandValidator : AbstractValidator<DeleteBusinessUnitCommand>
{
    public DeleteBusinessUnitCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}
