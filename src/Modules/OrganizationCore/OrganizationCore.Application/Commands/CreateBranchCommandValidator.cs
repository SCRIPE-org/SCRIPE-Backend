using FluentValidation;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Validator for CreateBranchCommandValidator.
/// </summary>
public sealed class CreateBranchCommandValidator : AbstractValidator<CreateBranchCommand>
{
    public CreateBranchCommandValidator()
    {
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.BusinessUnitId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TimeZone).MaximumLength(200);
        }
}
