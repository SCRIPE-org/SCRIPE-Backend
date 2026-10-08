using FluentValidation;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Validator for UploadTenantLogoCommandValidator.
/// </summary>
public sealed class UploadTenantLogoCommandValidator : AbstractValidator<UploadTenantLogoCommand>
{
    public UploadTenantLogoCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.FileStream).NotNull();
            RuleFor(v => v.FileName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.FileSize).NotEmpty();
        }
}
