using FluentValidation;
using Marketplace.Application.Commands;

namespace Marketplace.Application.Validators;

/// <summary>
/// Validator for RegisterDeveloperProfileCommand.
/// </summary>
public sealed class RegisterDeveloperProfileCommandValidator : AbstractValidator<RegisterDeveloperProfileCommand>
{
    public RegisterDeveloperProfileCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.DeveloperName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Website).NotEmpty().MaximumLength(200);
            RuleFor(v => v.SupportEmail).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Bio).NotEmpty().MaximumLength(200);
    }
}

/// <summary>
/// Validator for UpdateDeveloperProfileCommand.
/// </summary>
public sealed class UpdateDeveloperProfileCommandValidator : AbstractValidator<UpdateDeveloperProfileCommand>
{
    public UpdateDeveloperProfileCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.DeveloperName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Website).NotEmpty().MaximumLength(200);
            RuleFor(v => v.SupportEmail).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Bio).NotEmpty().MaximumLength(200);
    }
}

/// <summary>
/// Validator for VerifyDeveloperCommand.
/// </summary>
public sealed class VerifyDeveloperCommandValidator : AbstractValidator<VerifyDeveloperCommand>
{
    public VerifyDeveloperCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}

/// <summary>
/// Validator for CreateAppListingCommand.
/// </summary>
public sealed class CreateAppListingCommandValidator : AbstractValidator<CreateAppListingCommand>
{
    public CreateAppListingCommandValidator()
    {
            RuleFor(v => v.PluginId).NotEmpty();
            RuleFor(v => v.DeveloperProfileId).NotEmpty();
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Tagline).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).NotEmpty().MaximumLength(2000);
            RuleFor(v => v.IconUrl).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Version).NotEmpty().MaximumLength(200);
    }
}

/// <summary>
/// Validator for UpdateAppListingCommand.
/// </summary>
public sealed class UpdateAppListingCommandValidator : AbstractValidator<UpdateAppListingCommand>
{
    public UpdateAppListingCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Tagline).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).NotEmpty().MaximumLength(2000);
            RuleFor(v => v.IconUrl).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Version).NotEmpty().MaximumLength(200);
    }
}

/// <summary>
/// Validator for SetAppPricingCommand.
/// </summary>
public sealed class SetAppPricingCommandValidator : AbstractValidator<SetAppPricingCommand>
{
    public SetAppPricingCommandValidator()
    {
            RuleFor(v => v.AppListingId).NotEmpty();
            RuleFor(v => v.Currency).NotEmpty().MaximumLength(200);
    }
}

/// <summary>
/// Validator for CreateAppCategoryCommand.
/// </summary>
public sealed class CreateAppCategoryCommandValidator : AbstractValidator<CreateAppCategoryCommand>
{
    public CreateAppCategoryCommandValidator()
    {
            RuleFor(v => v.NameEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.NameAr).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Slug).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Icon).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).NotEmpty().MaximumLength(2000);
    }
}

/// <summary>
/// Validator for UpdateAppCategoryCommand.
/// </summary>
public sealed class UpdateAppCategoryCommandValidator : AbstractValidator<UpdateAppCategoryCommand>
{
    public UpdateAppCategoryCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.NameEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.NameAr).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Slug).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Icon).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).NotEmpty().MaximumLength(2000);
    }
}

/// <summary>
/// Validator for SubmitAppForReviewCommand.
/// </summary>
public sealed class SubmitAppForReviewCommandValidator : AbstractValidator<SubmitAppForReviewCommand>
{
    public SubmitAppForReviewCommandValidator()
    {
            RuleFor(v => v.AppListingId).NotEmpty();
            RuleFor(v => v.PluginVersionId).NotEmpty();
            RuleFor(v => v.ManifestJson).MaximumLength(200).When(v => v.ManifestJson != null);
    }
}

/// <summary>
/// Validator for ApproveSubmissionCommand.
/// </summary>
public sealed class ApproveSubmissionCommandValidator : AbstractValidator<ApproveSubmissionCommand>
{
    public ApproveSubmissionCommandValidator()
    {
            RuleFor(v => v.SubmissionId).NotEmpty();
            RuleFor(v => v.Feedback).NotEmpty().MaximumLength(200);
    }
}

/// <summary>
/// Validator for RejectSubmissionCommand.
/// </summary>
public sealed class RejectSubmissionCommandValidator : AbstractValidator<RejectSubmissionCommand>
{
    public RejectSubmissionCommandValidator()
    {
            RuleFor(v => v.SubmissionId).NotEmpty();
            RuleFor(v => v.Feedback).NotEmpty().MaximumLength(200);
    }
}

/// <summary>
/// Validator for RequestRevisionsCommand.
/// </summary>
public sealed class RequestRevisionsCommandValidator : AbstractValidator<RequestRevisionsCommand>
{
    public RequestRevisionsCommandValidator()
    {
            RuleFor(v => v.SubmissionId).NotEmpty();
            RuleFor(v => v.Feedback).NotEmpty().MaximumLength(200);
    }
}

/// <summary>
/// Validator for CreateAppReviewCommand.
/// </summary>
public sealed class CreateAppReviewCommandValidator : AbstractValidator<CreateAppReviewCommand>
{
    public CreateAppReviewCommandValidator()
    {
            RuleFor(v => v.AppListingId).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.UserId).NotEmpty();
            RuleFor(v => v.Title).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Content).NotEmpty().MaximumLength(200);
    }
}

/// <summary>
/// Validator for PurchaseAppCommand.
/// </summary>
public sealed class PurchaseAppCommandValidator : AbstractValidator<PurchaseAppCommand>
{
    public PurchaseAppCommandValidator()
    {
            RuleFor(v => v.AppListingId).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
    }
}
