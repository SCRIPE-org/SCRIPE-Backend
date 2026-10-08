using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Validator for BulkDeleteAdminsCommandValidator.
/// </summary>
public sealed class BulkDeleteAdminsCommandValidator : AbstractValidator<BulkDeleteAdminsCommand>
{
    public BulkDeleteAdminsCommandValidator()
    {
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
        }
}
