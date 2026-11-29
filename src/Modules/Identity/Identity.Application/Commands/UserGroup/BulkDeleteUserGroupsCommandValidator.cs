using FluentValidation;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Validator for BulkDeleteUserGroupsCommand.
/// </summary>
public sealed class BulkDeleteUserGroupsCommandValidator
    : AbstractValidator<BulkDeleteUserGroupsCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BulkDeleteUserGroupsCommandValidator"/> class.
    /// </summary>
    public BulkDeleteUserGroupsCommandValidator()
    {
        RuleFor(v => v.Ids).NotEmpty();
    }
}
