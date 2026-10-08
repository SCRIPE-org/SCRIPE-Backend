using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for CompleteOidcWorkspaceSelectionCommand.
/// </summary>
public sealed class CompleteOidcWorkspaceSelectionCommandValidator : AbstractValidator<CompleteOidcWorkspaceSelectionCommand>
{
    public CompleteOidcWorkspaceSelectionCommandValidator()
    {
            RuleFor(v => v.Token).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.IpAddress).MaximumLength(200).When(v => v.IpAddress != null);
    }
}
