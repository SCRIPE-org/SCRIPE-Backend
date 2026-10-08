using FluentValidation;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Validator for BulkUpdateAllUserGroupsStatusCommandValidator.
/// </summary>
public sealed class BulkUpdateAllUserGroupsStatusCommandValidator : AbstractValidator<BulkUpdateAllUserGroupsStatusCommand>
{
    public BulkUpdateAllUserGroupsStatusCommandValidator()
    {
            RuleFor(v => v.Filter).NotNull();
            RuleFor(v => v.IsActive).NotNull();
            RuleFor(v => v.false).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
