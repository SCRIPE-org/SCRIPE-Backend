using FluentValidation;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Validator for BulkDeleteRolesCommand.
/// </summary>
public sealed class BulkDeleteRolesCommandValidator : AbstractValidator<BulkDeleteRolesCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BulkDeleteRolesCommandValidator"/> class.
    /// </summary>
    public BulkDeleteRolesCommandValidator()
    {
        RuleFor(v => v.Ids).NotEmpty();
    }
}
