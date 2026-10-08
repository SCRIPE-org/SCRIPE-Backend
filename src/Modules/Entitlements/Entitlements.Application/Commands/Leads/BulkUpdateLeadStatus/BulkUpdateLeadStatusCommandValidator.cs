using FluentValidation;

namespace Entitlements.Application.Commands.Leads.BulkUpdateLeadStatus;

/// <summary>
/// Validator for BulkUpdateLeadStatusCommandValidator.
/// </summary>
public sealed class BulkUpdateLeadStatusCommandValidator : AbstractValidator<BulkUpdateLeadStatusCommand>
{
    public BulkUpdateLeadStatusCommandValidator()
    {
            RuleFor(v => v.call).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
