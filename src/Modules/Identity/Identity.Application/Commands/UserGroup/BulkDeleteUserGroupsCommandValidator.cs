using FluentValidation;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Validator for BulkDeleteUserGroupsCommand.
/// </summary>
public sealed class BulkDeleteUserGroupsCommandValidator
    : AbstractValidator<BulkDeleteUserGroupsCommand>
{
    public BulkDeleteUserGroupsCommandValidator()
    {
        RuleFor(v => v.Ids).NotEmpty();
    }
}
