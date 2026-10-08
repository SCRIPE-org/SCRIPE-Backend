using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Validator for BulkDeleteUsersCommandValidator.
/// </summary>
public sealed class BulkDeleteUsersCommandValidator : AbstractValidator<BulkDeleteUsersCommand>
{
    public BulkDeleteUsersCommandValidator()
    {
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
        }
}
