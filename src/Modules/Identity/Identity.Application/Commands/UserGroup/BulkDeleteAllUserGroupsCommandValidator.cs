using FluentValidation;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Validator for BulkDeleteAllUserGroupsCommand.
/// </summary>
public sealed class BulkDeleteAllUserGroupsCommandValidator
    : AbstractValidator<BulkDeleteAllUserGroupsCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BulkDeleteAllUserGroupsCommandValidator"/> class.
    /// </summary>
    public BulkDeleteAllUserGroupsCommandValidator()
    {
        // Specific rules were not generated
    }
}
