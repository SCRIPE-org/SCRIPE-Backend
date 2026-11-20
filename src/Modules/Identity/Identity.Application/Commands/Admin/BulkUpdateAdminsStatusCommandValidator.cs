using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Validator for BulkUpdateAdminsStatusCommand.
/// </summary>
public sealed class BulkUpdateAdminsStatusCommandValidator
    : AbstractValidator<BulkUpdateAdminsStatusCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BulkUpdateAdminsStatusCommandValidator"/> class.
    /// </summary>
    public BulkUpdateAdminsStatusCommandValidator()
    {
        RuleFor(v => v.Search).MaximumLength(200).When(v => v.Search != null);
    }
}
