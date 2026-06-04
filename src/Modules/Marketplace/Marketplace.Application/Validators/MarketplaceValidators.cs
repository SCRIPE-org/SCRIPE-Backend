using FluentValidation;
using Marketplace.Application.Commands;

namespace Marketplace.Application.Validators;

// ═══════════════════════════════════════════════════════════════
//  DEVELOPER PROFILE VALIDATORS
// ═══════════════════════════════════════════════════════════════

/// <summary>Validates the RegisterDeveloperProfileCommand ensuring tenant, name, email, and URL rules.</summary>
public class RegisterDeveloperProfileCommandValidator : AbstractValidator<RegisterDeveloperProfileCommand>
{
    /// <summary>Initializes validation rules for developer registration.</summary>
    public RegisterDeveloperProfileCommandValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty().WithMessage("Tenant ID is required.");
        RuleFor(x => x.DeveloperName)
            .NotEmpty().WithMessage("Developer name is required.")
            .MaximumLength(200).WithMessage("Developer name must not exceed 200 characters.");
        RuleFor(x => x.SupportEmail)
            .NotEmpty().WithMessage("Support email is required.")
            .EmailAddress().WithMessage("Support email must be a valid email address.")
            .MaximumLength(300).WithMessage("Support email must not exceed 300 characters.");
        RuleFor(x => x.Website)
            .Must(url => string.IsNullOrWhiteSpace(url) || Uri.TryCreate(url, UriKind.Absolute, out _))
            .WithMessage("Website must be a valid absolute URL.");
        RuleFor(x => x.Bio)
            .MaximumLength(2000).WithMessage("Bio must not exceed 2000 characters.");
    }
}

/// <summary>Validates the UpdateDeveloperProfileCommand ensuring required fields and format constraints.</summary>
public class UpdateDeveloperProfileCommandValidator : AbstractValidator<UpdateDeveloperProfileCommand>
{
    /// <summary>Initializes validation rules for developer profile updates.</summary>
    public UpdateDeveloperProfileCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Profile ID is required.");
        RuleFor(x => x.DeveloperName)
            .NotEmpty().WithMessage("Developer name is required.")
            .MaximumLength(200).WithMessage("Developer name must not exceed 200 characters.");
        RuleFor(x => x.SupportEmail)
            .NotEmpty().WithMessage("Support email is required.")
            .EmailAddress().WithMessage("Support email must be a valid email address.");
    }
}

/// <summary>Validates the VerifyDeveloperCommand ensuring the profile ID is present.</summary>
public class VerifyDeveloperCommandValidator : AbstractValidator<VerifyDeveloperCommand>
{
    /// <summary>Initializes validation rules for developer verification.</summary>
    public VerifyDeveloperCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Developer profile ID is required.");
    }
}

// ═══════════════════════════════════════════════════════════════
//  APP LISTING VALIDATORS
// ═══════════════════════════════════════════════════════════════

/// <summary>Validates the CreateAppListingCommand enforcing name, tagline, description, version, and URL rules.</summary>
public class CreateAppListingCommandValidator : AbstractValidator<CreateAppListingCommand>
{
    /// <summary>Initializes validation rules for app listing creation.</summary>
    public CreateAppListingCommandValidator()
    {
        RuleFor(x => x.PluginId).NotEmpty().WithMessage("Plugin ID is required.");
        RuleFor(x => x.DeveloperProfileId).NotEmpty().WithMessage("Developer profile ID is required.");
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("App name is required.")
            .MaximumLength(200).WithMessage("App name must not exceed 200 characters.");
        RuleFor(x => x.Tagline)
            .NotEmpty().WithMessage("Tagline is required.")
            .MaximumLength(300).WithMessage("Tagline must not exceed 300 characters.");
        RuleFor(x => x.Description)
            .NotEmpty().WithMessage("Description is required.")
            .MaximumLength(5000).WithMessage("Description must not exceed 5000 characters.");
        RuleFor(x => x.IconUrl)
            .Must(url => string.IsNullOrWhiteSpace(url) || Uri.TryCreate(url, UriKind.Absolute, out _))
            .WithMessage("Icon URL must be a valid absolute URL.");
        RuleFor(x => x.Version)
            .NotEmpty().WithMessage("Version is required.")
            .MaximumLength(50).WithMessage("Version must not exceed 50 characters.");
    }
}

/// <summary>Validates the UpdateAppListingCommand enforcing name, tagline, description, and version rules.</summary>
public class UpdateAppListingCommandValidator : AbstractValidator<UpdateAppListingCommand>
{
    /// <summary>Initializes validation rules for app listing updates.</summary>
    public UpdateAppListingCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Listing ID is required.");
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("App name is required.")
            .MaximumLength(200).WithMessage("App name must not exceed 200 characters.");
        RuleFor(x => x.Tagline)
            .NotEmpty().WithMessage("Tagline is required.")
            .MaximumLength(300).WithMessage("Tagline must not exceed 300 characters.");
        RuleFor(x => x.Description)
            .NotEmpty().WithMessage("Description is required.")
            .MaximumLength(5000).WithMessage("Description must not exceed 5000 characters.");
        RuleFor(x => x.Version)
            .NotEmpty().WithMessage("Version is required.")
            .MaximumLength(50).WithMessage("Version must not exceed 50 characters.");
    }
}

// ═══════════════════════════════════════════════════════════════
//  APP PRICING VALIDATORS
// ═══════════════════════════════════════════════════════════════

/// <summary>Validates the SetAppPricingCommand enforcing pricing model, amount, currency, and trial day rules.</summary>
public class SetAppPricingCommandValidator : AbstractValidator<SetAppPricingCommand>
{
    /// <summary>Initializes validation rules for pricing configuration.</summary>
    public SetAppPricingCommandValidator()
    {
        RuleFor(x => x.AppListingId).NotEmpty().WithMessage("App listing ID is required.");
        RuleFor(x => x.Model).IsInEnum().WithMessage("Invalid pricing model.");
        RuleFor(x => x.Price)
            .GreaterThanOrEqualTo(0).WithMessage("Price must be non-negative.");
        RuleFor(x => x.Currency)
            .NotEmpty().WithMessage("Currency is required.")
            .Length(3).WithMessage("Currency must be a 3-letter ISO code.");
        RuleFor(x => x.TrialDays)
            .GreaterThanOrEqualTo(0).WithMessage("Trial days must be non-negative.")
            .LessThanOrEqualTo(365).WithMessage("Trial days must not exceed 365.");
    }
}

// ═══════════════════════════════════════════════════════════════
//  APP CATEGORY VALIDATORS
// ═══════════════════════════════════════════════════════════════

/// <summary>Validates the CreateAppCategoryCommand enforcing bilingual names, slug format, and sort order.</summary>
public class CreateAppCategoryCommandValidator : AbstractValidator<CreateAppCategoryCommand>
{
    /// <summary>Initializes validation rules for category creation including slug regex check.</summary>
    public CreateAppCategoryCommandValidator()
    {
        RuleFor(x => x.NameEn)
            .NotEmpty().WithMessage("English name is required.")
            .MaximumLength(200).WithMessage("English name must not exceed 200 characters.");
        RuleFor(x => x.NameAr)
            .NotEmpty().WithMessage("Arabic name is required.")
            .MaximumLength(200).WithMessage("Arabic name must not exceed 200 characters.");
        RuleFor(x => x.Slug)
            .NotEmpty().WithMessage("Slug is required.")
            .MaximumLength(100).WithMessage("Slug must not exceed 100 characters.")
            .Matches(@"^[a-z0-9\-]+$").WithMessage("Slug must be lowercase alphanumeric with hyphens.");
        RuleFor(x => x.Icon)
            .MaximumLength(100).WithMessage("Icon must not exceed 100 characters.");
        RuleFor(x => x.Description)
            .MaximumLength(500).WithMessage("Description must not exceed 500 characters.");
        RuleFor(x => x.SortOrder)
            .GreaterThanOrEqualTo(0).WithMessage("Sort order must be non-negative.");
    }
}

/// <summary>Validates the UpdateAppCategoryCommand enforcing required fields and slug format.</summary>
public class UpdateAppCategoryCommandValidator : AbstractValidator<UpdateAppCategoryCommand>
{
    /// <summary>Initializes validation rules for category updates.</summary>
    public UpdateAppCategoryCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Category ID is required.");
        RuleFor(x => x.NameEn)
            .NotEmpty().WithMessage("English name is required.")
            .MaximumLength(200).WithMessage("English name must not exceed 200 characters.");
        RuleFor(x => x.NameAr)
            .NotEmpty().WithMessage("Arabic name is required.")
            .MaximumLength(200).WithMessage("Arabic name must not exceed 200 characters.");
        RuleFor(x => x.Slug)
            .NotEmpty().WithMessage("Slug is required.")
            .Matches(@"^[a-z0-9\-]+$").WithMessage("Slug must be lowercase alphanumeric with hyphens.");
    }
}

// ═══════════════════════════════════════════════════════════════
//  APP SUBMISSION VALIDATORS
// ═══════════════════════════════════════════════════════════════

/// <summary>Validates the SubmitAppForReviewCommand ensuring both listing and version IDs are present.</summary>
public class SubmitAppForReviewCommandValidator : AbstractValidator<SubmitAppForReviewCommand>
{
    /// <summary>Initializes validation rules for app submission.</summary>
    public SubmitAppForReviewCommandValidator()
    {
        RuleFor(x => x.AppListingId).NotEmpty().WithMessage("App listing ID is required.");
        RuleFor(x => x.PluginVersionId).NotEmpty().WithMessage("Plugin version ID is required.");
    }
}

/// <summary>Validates the ApproveSubmissionCommand ensuring ID is present and feedback is within limits.</summary>
public class ApproveSubmissionCommandValidator : AbstractValidator<ApproveSubmissionCommand>
{
    /// <summary>Initializes validation rules for submission approval.</summary>
    public ApproveSubmissionCommandValidator()
    {
        RuleFor(x => x.SubmissionId).NotEmpty().WithMessage("Submission ID is required.");
        RuleFor(x => x.Feedback)
            .MaximumLength(2000).WithMessage("Feedback must not exceed 2000 characters.");
    }
}

/// <summary>Validates the RejectSubmissionCommand ensuring feedback is mandatory and within limits.</summary>
public class RejectSubmissionCommandValidator : AbstractValidator<RejectSubmissionCommand>
{
    /// <summary>Initializes validation rules for submission rejection (feedback is required).</summary>
    public RejectSubmissionCommandValidator()
    {
        RuleFor(x => x.SubmissionId).NotEmpty().WithMessage("Submission ID is required.");
        RuleFor(x => x.Feedback)
            .NotEmpty().WithMessage("Rejection feedback is required.")
            .MaximumLength(2000).WithMessage("Feedback must not exceed 2000 characters.");
    }
}

/// <summary>Validates the RequestRevisionsCommand ensuring revision notes are mandatory.</summary>
public class RequestRevisionsCommandValidator : AbstractValidator<RequestRevisionsCommand>
{
    /// <summary>Initializes validation rules for revision requests.</summary>
    public RequestRevisionsCommandValidator()
    {
        RuleFor(x => x.SubmissionId).NotEmpty().WithMessage("Submission ID is required.");
        RuleFor(x => x.Feedback)
            .NotEmpty().WithMessage("Revision feedback is required.")
            .MaximumLength(2000).WithMessage("Feedback must not exceed 2000 characters.");
    }
}

// ═══════════════════════════════════════════════════════════════
//  APP REVIEW VALIDATORS
// ═══════════════════════════════════════════════════════════════

/// <summary>Validates the CreateAppReviewCommand enforcing rating range (1–5), title, and content requirements.</summary>
public class CreateAppReviewCommandValidator : AbstractValidator<CreateAppReviewCommand>
{
    /// <summary>Initializes validation rules for user review creation.</summary>
    public CreateAppReviewCommandValidator()
    {
        RuleFor(x => x.AppListingId).NotEmpty().WithMessage("App listing ID is required.");
        RuleFor(x => x.TenantId).NotEmpty().WithMessage("Tenant ID is required.");
        RuleFor(x => x.UserId).NotEmpty().WithMessage("User ID is required.");
        RuleFor(x => x.Rating)
            .InclusiveBetween(1, 5).WithMessage("Rating must be between 1 and 5.");
        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Review title is required.")
            .MaximumLength(200).WithMessage("Title must not exceed 200 characters.");
        RuleFor(x => x.Content)
            .NotEmpty().WithMessage("Review content is required.")
            .MaximumLength(2000).WithMessage("Content must not exceed 2000 characters.");
    }
}

// ═══════════════════════════════════════════════════════════════
//  APP PURCHASE VALIDATORS
// ═══════════════════════════════════════════════════════════════

/// <summary>Validates the PurchaseAppCommand ensuring listing and tenant IDs are present.</summary>
public class PurchaseAppCommandValidator : AbstractValidator<PurchaseAppCommand>
{
    /// <summary>Initializes validation rules for app purchase.</summary>
    public PurchaseAppCommandValidator()
    {
        RuleFor(x => x.AppListingId).NotEmpty().WithMessage("App listing ID is required.");
        RuleFor(x => x.TenantId).NotEmpty().WithMessage("Tenant ID is required.");
    }
}
