using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for CompleteOidcWorkspaceSelectionCommand.
/// </summary>
public sealed class CompleteOidcWorkspaceSelectionCommandValidator
    : AbstractValidator<CompleteOidcWorkspaceSelectionCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CompleteOidcWorkspaceSelectionCommandValidator"/> class.
    /// </summary>
    public CompleteOidcWorkspaceSelectionCommandValidator()
    {
        RuleFor(v => v.Token).NotEmpty().MaximumLength(200);
        RuleFor(v => v.TenantId).NotEmpty();
        RuleFor(v => v.IpAddress).MaximumLength(200).When(v => v.IpAddress != null);
    }
}
