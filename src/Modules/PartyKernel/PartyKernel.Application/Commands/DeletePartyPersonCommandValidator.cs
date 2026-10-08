using FluentValidation;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Validator for DeletePartyPersonCommand.
/// </summary>
public sealed class DeletePartyPersonCommandValidator : AbstractValidator<DeletePartyPersonCommand>
{
    public DeletePartyPersonCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}
