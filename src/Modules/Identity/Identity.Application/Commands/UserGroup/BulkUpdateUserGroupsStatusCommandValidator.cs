using FluentValidation;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Validator for BulkUpdateUserGroupsStatusCommand.
/// </summary>
public sealed class BulkUpdateUserGroupsStatusCommandValidator : AbstractValidator<BulkUpdateUserGroupsStatusCommand>
{
    public BulkUpdateUserGroupsStatusCommandValidator()
    {
            RuleFor(v => v.Ids).NotEmpty();
    }
}
