using FluentValidation;

namespace PartyKernel.Application.Commands;

public sealed class UpdatePersonCommandValidator : AbstractValidator<UpdatePersonCommand>
{
    public UpdatePersonCommandValidator()
    {
        RuleFor(x => x.PartyId).NotEmpty();
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(300);
        RuleFor(x => x.DisplayName).MaximumLength(300);
        RuleFor(x => x.GivenName).MaximumLength(150);
        RuleFor(x => x.MiddleNames).MaximumLength(300);
        RuleFor(x => x.FamilyName).MaximumLength(150);
        RuleFor(x => x.RowVersion)
            .Cascade(CascadeMode.Stop)
            .NotNull()
            .WithMessage("RowVersion is required for Person updates.")
            .Must(value => value is { Length: 16 })
            .WithMessage("RowVersion must be a 16-byte base64 concurrency token.");
    }
}
