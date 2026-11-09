using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Validator for BulkUpdateAdminsStatusCommand.
/// </summary>
public sealed class BulkUpdateAdminsStatusCommandValidator
    : AbstractValidator<BulkUpdateAdminsStatusCommand>
{
    public BulkUpdateAdminsStatusCommandValidator()
    {
        RuleFor(v => v.Search).MaximumLength(200).When(v => v.Search != null);
    }
}
