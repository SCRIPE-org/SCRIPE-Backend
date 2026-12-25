using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Validator for BulkUpdateAdminsStatusCommand.
/// </summary>
public sealed class BulkUpdateUsersStatusCommandValidator
    : AbstractValidator<BulkUpdateUsersStatusCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BulkUpdateAdminsStatusCommandValidator"/> class.
    /// </summary>
    public BulkUpdateUsersStatusCommandValidator()
    {
        RuleFor(v => v.Search).MaximumLength(200).When(v => v.Search != null);
    }
}
