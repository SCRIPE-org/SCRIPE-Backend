using FluentValidation;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Validator for BulkDeleteAllUserGroupsCommandValidator.
/// </summary>
public sealed class BulkDeleteAllUserGroupsCommandValidator : AbstractValidator<BulkDeleteAllUserGroupsCommand>
{
    public BulkDeleteAllUserGroupsCommandValidator()
    {
            RuleFor(v => v.Filter).NotNull();
            RuleFor(v => v.false).NotNull();
        }
}
