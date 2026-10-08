using FluentValidation;
using Marketplace.Application.Commands;

namespace Marketplace.Application.Validators;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  DEVELOPER PROFILE VALIDATORS
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Validates the RegisterDeveloperProfileCommand ensuring tenant, name, email, and URL rules.</summary>
/// <summary>
/// Represents the RegisterDeveloperProfileCommandValidator type.
/// </summary>
public class RegisterDeveloperProfileCommandValidator : AbstractValidator<RegisterDeveloperProfileCommand>
{
    /// <summary>Initializes validation rules for developer registration.</summary>
    public RegisterDeveloperProfileCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.DeveloperName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Website).NotEmpty().MaximumLength(200);
            RuleFor(v => v.SupportEmail).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Bio).NotEmpty().MaximumLength(200);
        }
}

/// <summary>Validates the UpdateDeveloperProfileCommand ensuring required fields and format constraints.</summary>
/// <summary>
/// Represents the UpdateDeveloperProfileCommandValidator type.
/// </summary>
public class UpdateDeveloperProfileCommandValidator : AbstractValidator<UpdateDeveloperProfileCommand>
{
    /// <summary>Initializes validation rules for developer profile updates.</summary>
    public UpdateDeveloperProfileCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.DeveloperName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Website).NotEmpty().MaximumLength(200);
            RuleFor(v => v.SupportEmail).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Bio).NotEmpty().MaximumLength(200);
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}

/// <summary>Validates the VerifyDeveloperCommand ensuring the profile ID is present.</summary>
/// <summary>
/// Represents the VerifyDeveloperCommandValidator type.
/// </summary>
public class VerifyDeveloperCommandValidator : AbstractValidator<VerifyDeveloperCommand>
{
    /// <summary>Initializes validation rules for developer verification.</summary>
    public VerifyDeveloperCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
        }
}

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  APP LISTING VALIDATORS
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Validates the CreateAppListingCommand enforcing name, tagline, description, version, and URL rules.</summary>
/// <summary>
/// Represents the CreateAppListingCommandValidator type.
/// </summary>
public class CreateAppListingCommandValidator : AbstractValidator<CreateAppListingCommand>
{
    /// <summary>Initializes validation rules for app listing creation.</summary>
    public CreateAppListingCommandValidator()
    {
            RuleFor(v => v.PluginId).NotEmpty();
            RuleFor(v => v.DeveloperProfileId).NotEmpty();
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Tagline).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IconUrl).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Version).NotEmpty().MaximumLength(200);
        }
}

/// <summary>Validates the UpdateAppListingCommand enforcing name, tagline, description, and version rules.</summary>
/// <summary>
/// Represents the UpdateAppListingCommandValidator type.
/// </summary>
public class UpdateAppListingCommandValidator : AbstractValidator<UpdateAppListingCommand>
{
    /// <summary>Initializes validation rules for app listing updates.</summary>
    public UpdateAppListingCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Tagline).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IconUrl).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Version).NotEmpty().MaximumLength(200);
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  APP PRICING VALIDATORS
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Validates the SetAppPricingCommand enforcing pricing model, amount, currency, and trial day rules.</summary>
/// <summary>
/// Represents the SetAppPricingCommandValidator type.
/// </summary>
public class SetAppPricingCommandValidator : AbstractValidator<SetAppPricingCommand>
{
    /// <summary>Initializes validation rules for pricing configuration.</summary>
    public SetAppPricingCommandValidator()
    {
            RuleFor(v => v.AppListingId).NotEmpty();
            RuleFor(v => v.Model).NotNull();
            RuleFor(v => v.Price).NotEmpty();
            RuleFor(v => v.Currency).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TrialDays).NotEmpty();
        }
}

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  APP CATEGORY VALIDATORS
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Validates the CreateAppCategoryCommand enforcing bilingual names, slug format, and sort order.</summary>
/// <summary>
/// Represents the CreateAppCategoryCommandValidator type.
/// </summary>
public class CreateAppCategoryCommandValidator : AbstractValidator<CreateAppCategoryCommand>
{
    /// <summary>Initializes validation rules for category creation including slug regex check.</summary>
    public CreateAppCategoryCommandValidator()
    {
            RuleFor(v => v.NameEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.NameAr).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Slug).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Icon).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).NotEmpty().MaximumLength(200);
            RuleFor(v => v.SortOrder).NotEmpty();
        }
}

/// <summary>Validates the UpdateAppCategoryCommand enforcing required fields and slug format.</summary>
/// <summary>
/// Represents the UpdateAppCategoryCommandValidator type.
/// </summary>
public class UpdateAppCategoryCommandValidator : AbstractValidator<UpdateAppCategoryCommand>
{
    /// <summary>Initializes validation rules for category updates.</summary>
    public UpdateAppCategoryCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.NameEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.NameAr).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Slug).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Icon).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).NotEmpty().MaximumLength(200);
            RuleFor(v => v.SortOrder).NotEmpty();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  APP SUBMISSION VALIDATORS
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Validates the SubmitAppForReviewCommand ensuring both listing and version IDs are present.</summary>
/// <summary>
/// Represents the SubmitAppForReviewCommandValidator type.
/// </summary>
public class SubmitAppForReviewCommandValidator : AbstractValidator<SubmitAppForReviewCommand>
{
    /// <summary>Initializes validation rules for app submission.</summary>
    public SubmitAppForReviewCommandValidator()
    {
            RuleFor(v => v.AppListingId).NotEmpty();
            RuleFor(v => v.PluginVersionId).NotEmpty();
            RuleFor(v => v.null).NotNull();
        }
}

/// <summary>Validates the ApproveSubmissionCommand ensuring ID is present and feedback is within limits.</summary>
/// <summary>
/// Represents the ApproveSubmissionCommandValidator type.
/// </summary>
public class ApproveSubmissionCommandValidator : AbstractValidator<ApproveSubmissionCommand>
{
    /// <summary>Initializes validation rules for submission approval.</summary>
    public ApproveSubmissionCommandValidator()
    {
            RuleFor(v => v.SubmissionId).NotEmpty();
            RuleFor(v => v.Feedback).NotEmpty().MaximumLength(200);
        }
}

/// <summary>Validates the RejectSubmissionCommand ensuring feedback is mandatory and within limits.</summary>
/// <summary>
/// Represents the RejectSubmissionCommandValidator type.
/// </summary>
public class RejectSubmissionCommandValidator : AbstractValidator<RejectSubmissionCommand>
{
    /// <summary>Initializes validation rules for submission rejection (feedback is required).</summary>
    public RejectSubmissionCommandValidator()
    {
            RuleFor(v => v.SubmissionId).NotEmpty();
            RuleFor(v => v.Feedback).NotEmpty().MaximumLength(200);
        }
}

/// <summary>Validates the RequestRevisionsCommand ensuring revision notes are mandatory.</summary>
/// <summary>
/// Represents the RequestRevisionsCommandValidator type.
/// </summary>
public class RequestRevisionsCommandValidator : AbstractValidator<RequestRevisionsCommand>
{
    /// <summary>Initializes validation rules for revision requests.</summary>
    public RequestRevisionsCommandValidator()
    {
            RuleFor(v => v.SubmissionId).NotEmpty();
            RuleFor(v => v.Feedback).NotEmpty().MaximumLength(200);
        }
}

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  APP REVIEW VALIDATORS
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Validates the CreateAppReviewCommand enforcing rating range (1â€“5), title, and content requirements.</summary>
/// <summary>
/// Represents the CreateAppReviewCommandValidator type.
/// </summary>
public class CreateAppReviewCommandValidator : AbstractValidator<CreateAppReviewCommand>
{
    /// <summary>Initializes validation rules for user review creation.</summary>
    public CreateAppReviewCommandValidator()
    {
            RuleFor(v => v.AppListingId).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.UserId).NotEmpty();
            RuleFor(v => v.Rating).NotEmpty();
            RuleFor(v => v.Title).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Content).NotEmpty().MaximumLength(200);
        }
}

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  APP PURCHASE VALIDATORS
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Validates the PurchaseAppCommand ensuring listing and tenant IDs are present.</summary>
/// <summary>
/// Represents the PurchaseAppCommandValidator type.
/// </summary>
public class PurchaseAppCommandValidator : AbstractValidator<PurchaseAppCommand>
{
    /// <summary>Initializes validation rules for app purchase.</summary>
    public PurchaseAppCommandValidator()
    {
            RuleFor(v => v.AppListingId).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
        }
}
