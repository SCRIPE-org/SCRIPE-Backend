using FluentValidation;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Validator for UpdatePartyPersonCommand.
/// </summary>
public sealed class UpdatePartyPersonCommandValidator : AbstractValidator<UpdatePartyPersonCommand>
{
    public UpdatePartyPersonCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.PartyId).NotEmpty();
            RuleFor(v => v.FirstName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.LastName).NotEmpty().MaximumLength(200);
    }
}
