using FluentValidation;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Validator for BulkDeleteAllRolesCommand.
/// </summary>
public sealed class BulkDeleteAllRolesCommandValidator
    : AbstractValidator<BulkDeleteAllRolesCommand>
{
    public BulkDeleteAllRolesCommandValidator()
    {
        // Specific rules were not generated
    }
}
