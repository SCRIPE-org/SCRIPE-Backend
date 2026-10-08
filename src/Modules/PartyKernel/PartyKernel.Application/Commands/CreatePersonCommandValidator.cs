using FluentValidation;

namespace PartyKernel.Application.Commands;

public sealed class CreatePersonCommandValidator : AbstractValidator<CreatePersonCommand>
{
    public CreatePersonCommandValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(150);
    }
}
