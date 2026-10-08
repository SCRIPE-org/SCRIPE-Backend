using FluentValidation;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Validator for ToggleSafeModeCommand.
/// </summary>
public sealed class ToggleSafeModeCommandValidator : AbstractValidator<ToggleSafeModeCommand>
{
    public ToggleSafeModeCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
    }
}
