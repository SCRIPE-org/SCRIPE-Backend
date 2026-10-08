using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Validator for BulkDeleteAdminsCommand.
/// </summary>
public sealed class BulkDeleteAdminsCommandValidator : AbstractValidator<BulkDeleteAdminsCommand>
{
    public BulkDeleteAdminsCommandValidator()
    {
            RuleFor(v => v.Search).MaximumLength(200).When(v => v.Search != null);
    }
}
