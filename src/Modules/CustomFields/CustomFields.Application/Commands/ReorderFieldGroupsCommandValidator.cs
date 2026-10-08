using FluentValidation;

namespace CustomFields.Application.Commands;

/// <summary>
/// Validator for ReorderFieldGroupsCommand.
/// </summary>
public sealed class ReorderFieldGroupsCommandValidator : AbstractValidator<ReorderFieldGroupsCommand>
{
    public ReorderFieldGroupsCommandValidator()
    {
            RuleFor(v => v.Items).NotNull();
    }
}
