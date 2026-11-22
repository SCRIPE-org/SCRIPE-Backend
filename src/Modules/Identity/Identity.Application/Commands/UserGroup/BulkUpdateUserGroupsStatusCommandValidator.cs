using FluentValidation;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Validator for BulkUpdateUserGroupsStatusCommand.
/// </summary>
public sealed class BulkUpdateUserGroupsStatusCommandValidator
    : AbstractValidator<BulkUpdateUserGroupsStatusCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BulkUpdateUserGroupsStatusCommandValidator"/> class.
    /// </summary>
    public BulkUpdateUserGroupsStatusCommandValidator()
    {
        RuleFor(v => v.Ids).NotEmpty();
    }
}
