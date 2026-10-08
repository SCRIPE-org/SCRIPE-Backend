using FluentValidation;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Validator for UploadTenantLogoCommand.
/// </summary>
public sealed class UploadTenantLogoCommandValidator : AbstractValidator<UploadTenantLogoCommand>
{
    public UploadTenantLogoCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.FileName).NotEmpty().MaximumLength(200);
    }
}
