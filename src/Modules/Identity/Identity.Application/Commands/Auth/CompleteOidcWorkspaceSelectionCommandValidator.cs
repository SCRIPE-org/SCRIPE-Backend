using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for CompleteOidcWorkspaceSelectionCommandValidator.
/// </summary>
public sealed class CompleteOidcWorkspaceSelectionCommandValidator : AbstractValidator<CompleteOidcWorkspaceSelectionCommand>
{
    public CompleteOidcWorkspaceSelectionCommandValidator()
    {
            RuleFor(v => v.Token).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TenantId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IpAddress).MaximumLength(200);
        }
}
