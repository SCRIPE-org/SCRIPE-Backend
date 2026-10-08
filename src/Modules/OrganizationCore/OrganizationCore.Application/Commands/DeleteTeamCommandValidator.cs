using FluentValidation;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Validator for DeleteTeamCommand.
/// </summary>
public sealed class DeleteTeamCommandValidator : AbstractValidator<DeleteTeamCommand>
{
    public DeleteTeamCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}
