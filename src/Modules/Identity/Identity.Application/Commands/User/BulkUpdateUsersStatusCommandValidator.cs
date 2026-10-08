using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Validator for BulkUpdateUsersStatusCommandValidator.
/// </summary>
public sealed class BulkUpdateUsersStatusCommandValidator : AbstractValidator<BulkUpdateUsersStatusCommand>
{
    public BulkUpdateUsersStatusCommandValidator()
    {
            RuleFor(v => v.IsActive).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
