using FluentValidation;

namespace CustomFields.Application.Commands;

/// <summary>
/// Validator for DeleteFieldVisibilityRuleCommand.
/// </summary>
public sealed class DeleteFieldVisibilityRuleCommandValidator : AbstractValidator<DeleteFieldVisibilityRuleCommand>
{
    public DeleteFieldVisibilityRuleCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}
