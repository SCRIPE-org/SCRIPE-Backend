using FluentValidation;

namespace Entitlements.Application.Commands.Leads.UpdateLeadStatus;

/// <summary>
/// Validator for UpdateLeadStatusByEncryptedIdCommandValidator.
/// </summary>
public sealed class UpdateLeadStatusByEncryptedIdCommandValidator : AbstractValidator<UpdateLeadStatusByEncryptedIdCommand>
{
    public UpdateLeadStatusByEncryptedIdCommandValidator()
    {
            RuleFor(v => v.EncryptedLeadId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.NewStatus).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.false).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
