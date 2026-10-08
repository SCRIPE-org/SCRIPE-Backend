using FluentValidation;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Validator for DeleteSiteCommand.
/// </summary>
public sealed class DeleteSiteCommandValidator : AbstractValidator<DeleteSiteCommand>
{
    public DeleteSiteCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}
