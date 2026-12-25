using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Validator for BulkDeleteAdminsCommand.
/// </summary>
public sealed class BulkDeleteUsersCommandValidator : AbstractValidator<BulkDeleteUsersCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BulkDeleteAdminsCommandValidator"/> class.
    /// </summary>
    public BulkDeleteUsersCommandValidator()
    {
        RuleFor(v => v.Search).MaximumLength(200).When(v => v.Search != null);
    }
}
