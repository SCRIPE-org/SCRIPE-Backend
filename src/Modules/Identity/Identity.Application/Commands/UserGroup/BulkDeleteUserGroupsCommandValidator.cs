using FluentValidation;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Validator for BulkDeleteUserGroupsCommandValidator.
/// </summary>
public sealed class BulkDeleteUserGroupsCommandValidator : AbstractValidator<BulkDeleteUserGroupsCommand>
{
    public BulkDeleteUserGroupsCommandValidator()
    {
            RuleFor(v => v.Ids).NotNull();
            RuleFor(v => v.false).NotNull();
        }
}
