using FluentValidation;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Validator for UpdatePartyCommand.
/// </summary>
public sealed class UpdatePartyCommandValidator : AbstractValidator<UpdatePartyCommand>
{
    public UpdatePartyCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.DisplayName).NotEmpty().MaximumLength(200);
    }
}
