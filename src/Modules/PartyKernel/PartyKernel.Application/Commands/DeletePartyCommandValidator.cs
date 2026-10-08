using FluentValidation;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Validator for DeletePartyCommand.
/// </summary>
public sealed class DeletePartyCommandValidator : AbstractValidator<DeletePartyCommand>
{
    public DeletePartyCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}
