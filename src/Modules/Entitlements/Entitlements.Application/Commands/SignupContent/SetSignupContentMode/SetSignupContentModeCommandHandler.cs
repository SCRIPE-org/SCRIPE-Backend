using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.SignupContent.SetSignupContentMode;

/// <summary>
/// Executes the business operations for processing the <see cref="SetSignupContentMode"/> command.
/// Integrates with atomic database tracking changes, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class SetSignupContentModeCommandHandler
    : IRequestHandler<SetSignupContentModeCommand, Result>
{
    private static readonly HashSet<string> ValidModes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Seeded",
        "Live",
    };

    private readonly ISignupContentSettingsRepository _settingsRepo;
    private readonly ISignupWelcomeContentRepository _welcomeRepo;
    private readonly ISignupTrustMarkRepository _trustMarkRepo;
    private readonly ISignupCustomerLogoRepository _logoRepo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;

    public SetSignupContentModeCommandHandler(
        ISignupContentSettingsRepository settingsRepo,
        ISignupWelcomeContentRepository welcomeRepo,
        ISignupTrustMarkRepository trustMarkRepo,
        ISignupCustomerLogoRepository logoRepo,
        IEntitlementsUnitOfWork unitOfWork
    )
    {
        _settingsRepo = settingsRepo;
        _welcomeRepo = welcomeRepo;
        _trustMarkRepo = trustMarkRepo;
        _logoRepo = logoRepo;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(SetSignupContentModeCommand request, CancellationToken ct)
    {
        if (!ValidModes.Contains(request.Mode))
            return Error.Validation(
                "invalid_mode",
                $"ContentMode must be 'Seeded' or 'Live'. Got: '{request.Mode}'."
            );

        if (string.Equals(request.Mode, "Live", StringComparison.OrdinalIgnoreCase))
        {
            var validation = await ValidateLiveContentAsync(ct);
            if (validation.IsFailure)
                return validation;
        }

        await _settingsRepo.UpsertAsync(request.Mode, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }

    private async Task<Result> ValidateLiveContentAsync(CancellationToken ct)
    {
        var welcome = await _welcomeRepo.GetActiveAsync(ct);
        if (
            welcome is null
            || string.IsNullOrWhiteSpace(welcome.HeadlineEn)
            || string.IsNullOrWhiteSpace(welcome.HeadlineAr)
            || string.IsNullOrWhiteSpace(welcome.SubcopyEn)
            || string.IsNullOrWhiteSpace(welcome.SubcopyAr)
            || string.IsNullOrWhiteSpace(welcome.CtaLabelEn)
            || string.IsNullOrWhiteSpace(welcome.CtaLabelAr)
            || string.IsNullOrWhiteSpace(welcome.TrustedByLabelEn)
            || string.IsNullOrWhiteSpace(welcome.TrustedByLabelAr)
            || welcome.TrustedByCount <= 0
        )
        {
            return Error.Validation(
                "signup_content.live_welcome_invalid",
                "Live mode requires complete active welcome content in English and Arabic."
            );
        }

        var realTrustMarks = await _trustMarkRepo.GetActiveAsync(realDataOnly: true, ct);
        if (realTrustMarks.Count == 0)
        {
            return Error.Validation(
                "signup_content.live_trust_marks_missing",
                "Live mode requires at least one active trust mark flagged as real data."
            );
        }

        var realLogos = await _logoRepo.GetActiveAsync(realDataOnly: true, ct);
        if (realLogos.Count == 0)
        {
            return Error.Validation(
                "signup_content.live_logos_missing",
                "Live mode requires at least one active customer logo flagged as real data."
            );
        }

        return Result.Success();
    }
}
