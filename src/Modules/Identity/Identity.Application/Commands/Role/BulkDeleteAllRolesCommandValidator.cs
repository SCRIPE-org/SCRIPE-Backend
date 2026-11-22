using FluentValidation;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Validator for BulkDeleteAllRolesCommand.
/// </summary>
public sealed class BulkDeleteAllRolesCommandValidator
    : AbstractValidator<BulkDeleteAllRolesCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BulkDeleteAllRolesCommandValidator"/> class.
    /// </summary>
    public BulkDeleteAllRolesCommandValidator()
    {
        // Specific rules were not generated
    }
}
