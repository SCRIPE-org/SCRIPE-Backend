using FluentValidation;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Validator for DeleteBusinessUnitCommandValidator.
/// </summary>
public sealed class DeleteBusinessUnitCommandValidator : AbstractValidator<DeleteBusinessUnitCommand>
{
    public DeleteBusinessUnitCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}
