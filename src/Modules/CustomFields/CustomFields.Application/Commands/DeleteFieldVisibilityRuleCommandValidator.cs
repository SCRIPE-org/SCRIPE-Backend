using FluentValidation;

namespace CustomFields.Application.Commands;

/// <summary>
/// Validator for DeleteFieldVisibilityRuleCommandValidator.
/// </summary>
public sealed class DeleteFieldVisibilityRuleCommandValidator : AbstractValidator<DeleteFieldVisibilityRuleCommand>
{
    public DeleteFieldVisibilityRuleCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}
