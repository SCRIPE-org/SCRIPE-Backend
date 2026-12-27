using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.SignupContent;

/// <summary>
/// Executes read operations to resolve the <see cref="GetUserSignupContent"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetUserSignupContentQueryHandler
    : IRequestHandler<GetUserSignupContentQuery, Result<UserSignupContentDto>>
{
    private readonly ISignupContentSettingsRepository _settingsRepo;
    private readonly ISignupWelcomeContentRepository _welcomeRepo;
    private readonly ISignupTrustMarkRepository _trustMarkRepo;
    private readonly ISignupCustomerLogoRepository _logoRepo;
    private readonly IIdEncryptionService _idEncryption;

    public GetUserSignupContentQueryHandler(
        ISignupContentSettingsRepository settingsRepo,
        ISignupWelcomeContentRepository welcomeRepo,
        ISignupTrustMarkRepository trustMarkRepo,
        ISignupCustomerLogoRepository logoRepo,
        IIdEncryptionService idEncryption
    )
    {
        _settingsRepo = settingsRepo;
        _welcomeRepo = welcomeRepo;
        _trustMarkRepo = trustMarkRepo;
        _logoRepo = logoRepo;
        _idEncryption = idEncryption;
    }

    public async Task<Result<UserSignupContentDto>> Handle(
        GetUserSignupContentQuery request,
        CancellationToken ct
    )
    {
        var settings = await _settingsRepo.GetDefaultAsync(ct);
        var mode = settings?.ContentMode ?? "Seeded";

        var welcome = await _welcomeRepo.GetActiveAsync(ct);
        // User sees all marks/logos regardless of mode; realDataOnly=false
        var trustMarks = await _trustMarkRepo.GetActiveAsync(realDataOnly: false, ct);
        var logos = await _logoRepo.GetActiveAsync(realDataOnly: false, ct);

        UserWelcomeContentDto? welcomeDto = null;
        if (welcome is not null)
        {
            welcomeDto = new UserWelcomeContentDto(
                Id: _idEncryption.Encrypt(welcome.Id),
                Key: welcome.Key,
                HeadlineEn: welcome.HeadlineEn,
                HeadlineAr: welcome.HeadlineAr,
                SubcopyEn: welcome.SubcopyEn,
                SubcopyAr: welcome.SubcopyAr,
                CtaLabelEn: welcome.CtaLabelEn,
                CtaLabelAr: welcome.CtaLabelAr,
                TrustedByCount: welcome.TrustedByCount,
                TrustedByLabelEn: welcome.TrustedByLabelEn,
                TrustedByLabelAr: welcome.TrustedByLabelAr,
                IsSystem: welcome.IsSystem
            );
        }

        var trustMarkDtos = trustMarks
            .Select(t => new UserTrustMarkDto(
                Id: _idEncryption.Encrypt(t.Id),
                Key: t.Key,
                Kind: t.Kind.ToString(),
                LabelEn: t.LabelEn,
                LabelAr: t.LabelAr,
                IconKey: t.IconKey,
                AssetUrl: t.AssetUrl,
                SortOrder: t.SortOrder,
                IsSystem: t.IsSystem,
                IsRealData: t.IsRealData
            ))
            .ToList();

        var logoDtos = logos
            .Select(l => new UserCustomerLogoDto(
                Id: _idEncryption.Encrypt(l.Id),
                Key: l.Key,
                Name: l.Name,
                AssetUrl: l.AssetUrl,
                SortOrder: l.SortOrder,
                IsSystem: l.IsSystem,
                IsRealData: l.IsRealData
            ))
            .ToList();

        return Result<UserSignupContentDto>.Success(
            new UserSignupContentDto(
                ContentMode: mode,
                WelcomeContent: welcomeDto
                    ?? new UserWelcomeContentDto(
                        string.Empty,
                        "default",
                        string.Empty,
                        string.Empty,
                        string.Empty,
                        string.Empty,
                        string.Empty,
                        string.Empty,
                        0,
                        string.Empty,
                        string.Empty,
                        false
                    ),
                TrustMarks: trustMarkDtos,
                CustomerLogos: logoDtos
            )
        );
    }
}
