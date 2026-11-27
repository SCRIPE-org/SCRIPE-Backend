using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Validator for <see cref="ResetAdminMfaCommand"/>.
/// </summary>
public sealed class ResetAdminMfaCommandValidator : AbstractValidator<ResetAdminMfaCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ResetAdminMfaCommandValidator"/> class.
    /// </summary>
    public ResetAdminMfaCommandValidator()
    {
        RuleFor(v => v.AdminId).NotEmpty();
        RuleFor(v => v.Reason).MaximumLength(500).When(v => v.Reason != null);
    }
}
