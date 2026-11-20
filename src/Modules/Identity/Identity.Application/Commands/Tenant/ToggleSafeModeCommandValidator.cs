using FluentValidation;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Validator for ToggleSafeModeCommand.
/// </summary>
public sealed class ToggleSafeModeCommandValidator : AbstractValidator<ToggleSafeModeCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ToggleSafeModeCommandValidator"/> class.
    /// </summary>
    public ToggleSafeModeCommandValidator()
    {
        RuleFor(v => v.TenantId).NotEmpty();
    }
}
