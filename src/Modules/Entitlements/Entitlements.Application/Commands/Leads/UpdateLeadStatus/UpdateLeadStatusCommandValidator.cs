using FluentValidation;

namespace Entitlements.Application.Commands.Leads.UpdateLeadStatus;

/// <summary>
/// Validator for UpdateLeadStatusCommandValidator.
/// </summary>
public sealed class UpdateLeadStatusCommandValidator : AbstractValidator<UpdateLeadStatusCommand>
{
    public UpdateLeadStatusCommandValidator()
    {
            RuleFor(v => v.LeadId).NotEmpty();
            RuleFor(v => v.NewStatus).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.true).NotNull();
            RuleFor(v => v.false).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
