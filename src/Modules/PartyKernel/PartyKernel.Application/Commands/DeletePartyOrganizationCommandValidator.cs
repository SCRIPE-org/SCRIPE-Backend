using FluentValidation;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Validator for DeletePartyOrganizationCommandValidator.
/// </summary>
public sealed class DeletePartyOrganizationCommandValidator : AbstractValidator<DeletePartyOrganizationCommand>
{
    public DeletePartyOrganizationCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}
