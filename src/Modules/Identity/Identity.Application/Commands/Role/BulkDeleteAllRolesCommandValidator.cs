using FluentValidation;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Validator for BulkDeleteAllRolesCommandValidator.
/// </summary>
public sealed class BulkDeleteAllRolesCommandValidator : AbstractValidator<BulkDeleteAllRolesCommand>
{
    public BulkDeleteAllRolesCommandValidator()
    {
            RuleFor(v => v.Filter).NotNull();
        }
}
