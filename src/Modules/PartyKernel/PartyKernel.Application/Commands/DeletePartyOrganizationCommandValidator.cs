using FluentValidation;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Validator for DeletePartyOrganizationCommand.
/// </summary>
public sealed class DeletePartyOrganizationCommandValidator
    : AbstractValidator<DeletePartyOrganizationCommand>
{
    public DeletePartyOrganizationCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}
