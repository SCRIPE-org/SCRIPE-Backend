using FluentValidation;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Validator for DeleteContactPointCommand.
/// </summary>
public sealed class DeleteContactPointCommandValidator : AbstractValidator<DeleteContactPointCommand>
{
    public DeleteContactPointCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}
