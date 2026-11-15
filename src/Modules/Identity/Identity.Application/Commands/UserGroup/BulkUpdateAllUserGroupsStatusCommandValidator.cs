using FluentValidation;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Validator for BulkUpdateAllUserGroupsStatusCommand.
/// </summary>
public sealed class BulkUpdateAllUserGroupsStatusCommandValidator
    : AbstractValidator<BulkUpdateAllUserGroupsStatusCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BulkUpdateAllUserGroupsStatusCommandValidator"/> class.
    /// </summary>
    public BulkUpdateAllUserGroupsStatusCommandValidator()
    {
        // Specific rules were not generated
    }
}
