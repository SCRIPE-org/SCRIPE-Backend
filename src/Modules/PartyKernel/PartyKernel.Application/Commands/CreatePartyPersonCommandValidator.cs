using FluentValidation;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Validator for CreatePartyPersonCommandValidator.
/// </summary>
public sealed class CreatePartyPersonCommandValidator : AbstractValidator<CreatePartyPersonCommand>
{
    public CreatePartyPersonCommandValidator()
    {
            RuleFor(v => v.PartyId).NotEmpty();
            RuleFor(v => v.FirstName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.LastName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IsMinor).NotNull();
        }
}
