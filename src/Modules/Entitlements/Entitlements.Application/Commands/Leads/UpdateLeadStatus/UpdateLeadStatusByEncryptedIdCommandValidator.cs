using FluentValidation;

namespace Entitlements.Application.Commands.Leads.UpdateLeadStatus;

/// <summary>
/// Validator for UpdateLeadStatusByEncryptedIdCommand.
/// </summary>
public sealed class UpdateLeadStatusByEncryptedIdCommandValidator : AbstractValidator<UpdateLeadStatusByEncryptedIdCommand>
{
    public UpdateLeadStatusByEncryptedIdCommandValidator()
    {
            RuleFor(v => v.EncryptedLeadId).NotEmpty();
            RuleFor(v => v.Notes).MaximumLength(2000).When(v => v.Notes != null);
            RuleFor(v => v.EmailSubjectOverride).MaximumLength(200).When(v => v.EmailSubjectOverride != null);
            RuleFor(v => v.EmailBodyOverride).MaximumLength(200).When(v => v.EmailBodyOverride != null);
    }
}
