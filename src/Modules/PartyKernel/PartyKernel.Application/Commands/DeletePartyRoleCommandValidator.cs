using FluentValidation;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Validator for DeletePartyRoleCommand.
/// </summary>
public sealed class DeletePartyRoleCommandValidator : AbstractValidator<DeletePartyRoleCommand>
{
    public DeletePartyRoleCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}
