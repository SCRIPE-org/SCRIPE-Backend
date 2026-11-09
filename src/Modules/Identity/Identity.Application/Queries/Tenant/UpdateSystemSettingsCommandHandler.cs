using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Application.Validation;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Executes the business operations for processing the <see cref="UpdateSystemSettings"/> command.
/// Integrates with atomic database tracking changes to validate rules, update records, and persist changes.
/// </summary>
public sealed class UpdateSystemSettingsCommandHandler
    : IRequestHandler<UpdateSystemSettingsCommand, Result>
{
    private readonly ICustomizationRepository _customizationRepo;
    private readonly IIdentityUnitOfWork _unitOfWork;

    public UpdateSystemSettingsCommandHandler(
        ICustomizationRepository customizationRepo,
        IIdentityUnitOfWork unitOfWork
    )
    {
        _customizationRepo = customizationRepo;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(UpdateSystemSettingsCommand request, CancellationToken ct)
    {
        var settings =
            await _customizationRepo.GetSystemSettingsAsync(ct)
            ?? new SystemSettings { Id = Guid.NewGuid() };

        if (request.DefaultThemeJson is not null)
            settings.DefaultThemeJson = request.DefaultThemeJson;
        if (request.LayoutCatalogJson is not null)
            settings.LayoutCatalogJson = request.LayoutCatalogJson;
        if (request.SlotRegistryJson is not null)
            settings.SlotRegistryJson = request.SlotRegistryJson;
        // Login branding defaults
        if (request.LoginBrandingJson is not null)
            settings.LoginBrandingJson = request.LoginBrandingJson;
        if (request.SlotConfigJson is not null)
            settings.SlotConfigJson = request.SlotConfigJson;
        if (request.DraftBrandingJson is not null)
            settings.DraftBrandingJson = request.DraftBrandingJson;
        if (request.DefaultCompanyName is not null)
            settings.DefaultCompanyName = request.DefaultCompanyName;
        if (request.DefaultLogoUrl is not null)
            settings.DefaultLogoUrl = request.DefaultLogoUrl;
        if (request.DefaultFaviconUrl is not null)
            settings.DefaultFaviconUrl = request.DefaultFaviconUrl;
        if (request.DefaultLoginHeadline is not null)
            settings.DefaultLoginHeadline = request.DefaultLoginHeadline;
        if (request.DefaultLoginSubtitle is not null)
            settings.DefaultLoginSubtitle = request.DefaultLoginSubtitle;
        if (request.DefaultPrimaryColor is not null)
            settings.DefaultPrimaryColor = request.DefaultPrimaryColor;
        if (request.DefaultSecondaryColor is not null)
            settings.DefaultSecondaryColor = request.DefaultSecondaryColor;
        if (request.DefaultTermsOfServiceUrl is not null)
            settings.DefaultTermsOfServiceUrl = request.DefaultTermsOfServiceUrl;
        if (request.DefaultPrivacyPolicyUrl is not null)
            settings.DefaultPrivacyPolicyUrl = request.DefaultPrivacyPolicyUrl;
        if (request.DashboardThemeJson is not null)
            settings.DashboardThemeJson = request.DashboardThemeJson;
        if (request.DraftDashboardThemeJson is not null)
        {
            // Sanitised on write — the draft reaches a CSS sink once published.
            settings.DraftDashboardThemeJson = DashboardThemeJsonValidator.ValidateAndSanitize(
                request.DraftDashboardThemeJson,
                out _
            );
        }

        await _customizationRepo.UpsertSystemSettingsAsync(settings, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
