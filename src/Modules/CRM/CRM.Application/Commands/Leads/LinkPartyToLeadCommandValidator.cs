using FluentValidation;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// FluentValidation validator for <see cref="LinkPartyToLeadCommand"/>.
/// </summary>
public sealed class LinkPartyToLeadCommandValidator : AbstractValidator<LinkPartyToLeadCommand>
{
    public LinkPartyToLeadCommandValidator()
    {
        RuleFor(x => x.LeadId)
            .NotEmpty()
            .WithMessage("Lead ID is required.");

        RuleFor(x => x.IdempotencyKey)
            .NotEmpty()
            .WithMessage("Idempotency key is required.")
            .Length(8, 128)
            .WithMessage("Idempotency key must be between 8 and 128 characters.");
    }
}
