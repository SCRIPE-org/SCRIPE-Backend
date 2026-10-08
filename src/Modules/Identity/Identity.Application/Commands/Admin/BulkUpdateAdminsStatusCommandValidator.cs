using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Validator for BulkUpdateAdminsStatusCommandValidator.
/// </summary>
public sealed class BulkUpdateAdminsStatusCommandValidator : AbstractValidator<BulkUpdateAdminsStatusCommand>
{
    public BulkUpdateAdminsStatusCommandValidator()
    {
            RuleFor(v => v.IsActive).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
