using FluentValidation;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Validator for CreateBusinessUnitCommand.
/// </summary>
public sealed class CreateBusinessUnitCommandValidator : AbstractValidator<CreateBusinessUnitCommand>
{
    public CreateBusinessUnitCommandValidator()
    {
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.LegalEntityId).NotEmpty();
    }
}
