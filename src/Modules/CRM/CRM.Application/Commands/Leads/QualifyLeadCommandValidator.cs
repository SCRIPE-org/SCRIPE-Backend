using CRM.Domain.Enums;
using FluentValidation;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// FluentValidation validator for <see cref="QualifyLeadCommand"/>.
/// </summary>
public sealed class QualifyLeadCommandValidator : AbstractValidator<QualifyLeadCommand>
{
    public QualifyLeadCommandValidator()
    {
        RuleFor(x => x.LeadId).NotEmpty().WithMessage("Lead ID is required.");

        RuleFor(x => x.IdempotencyKey)
            .NotEmpty()
            .WithMessage("Idempotency key is required.")
            .Length(8, 128)
            .WithMessage("Idempotency key must be between 8 and 128 characters.");

        When(
            x => x.Decision == QualificationDecision.Disqualified,
            () =>
            {
                RuleFor(x => x.DisqualificationReasonCode)
                    .NotEmpty()
                    .WithMessage(
                        "Disqualification reason code is required when disqualifying a lead."
                    );
            }
        );
    }
}
