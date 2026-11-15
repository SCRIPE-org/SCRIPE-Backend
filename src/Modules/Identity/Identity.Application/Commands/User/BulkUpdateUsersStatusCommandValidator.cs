using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Validator for BulkUpdateUsersStatusCommand.
/// </summary>
public sealed class BulkUpdateUsersStatusCommandValidator
    : AbstractValidator<BulkUpdateUsersStatusCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BulkUpdateUsersStatusCommandValidator"/> class.
    /// </summary>
    public BulkUpdateUsersStatusCommandValidator()
    {
        RuleFor(v => v.Search).MaximumLength(200).When(v => v.Search != null);
    }
}
