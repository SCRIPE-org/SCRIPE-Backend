using FluentValidation;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Validator for BulkDeleteRolesCommand.
/// </summary>
public sealed class BulkDeleteRolesCommandValidator : AbstractValidator<BulkDeleteRolesCommand>
{
    public BulkDeleteRolesCommandValidator()
    {
            RuleFor(v => v.Ids).NotEmpty();
    }
}
