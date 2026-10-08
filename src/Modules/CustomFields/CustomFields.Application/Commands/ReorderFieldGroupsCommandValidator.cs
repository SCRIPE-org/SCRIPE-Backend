using FluentValidation;

namespace CustomFields.Application.Commands;

/// <summary>
/// Validator for ReorderFieldGroupsCommandValidator.
/// </summary>
public sealed class ReorderFieldGroupsCommandValidator : AbstractValidator<ReorderFieldGroupsCommand>
{
    public ReorderFieldGroupsCommandValidator()
    {
            RuleFor(v => v.Items).NotNull();
        }
}
