using FluentValidation;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Validator for BulkUpdateUserGroupsStatusCommandValidator.
/// </summary>
public sealed class BulkUpdateUserGroupsStatusCommandValidator : AbstractValidator<BulkUpdateUserGroupsStatusCommand>
{
    public BulkUpdateUserGroupsStatusCommandValidator()
    {
            RuleFor(v => v.Ids).NotNull();
            RuleFor(v => v.IsActive).NotNull();
            RuleFor(v => v.false).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
