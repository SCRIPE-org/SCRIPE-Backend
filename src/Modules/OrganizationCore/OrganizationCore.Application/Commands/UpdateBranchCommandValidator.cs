using FluentValidation;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Validator for UpdateBranchCommand.
/// </summary>
public sealed class UpdateBranchCommandValidator : AbstractValidator<UpdateBranchCommand>
{
    public UpdateBranchCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.BusinessUnitId).NotEmpty();
            RuleFor(v => v.TimeZone).MaximumLength(200).When(v => v.TimeZone != null);
    }
}
