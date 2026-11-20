using AstraFlow.Assertions;
using Core.Application.Common;
using Entitlements.Application.Queries.Onboarding.GetSignupWelcomeContent;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using NSubstitute;

namespace Entitlements.Application.Tests;

/// <summary>
/// Tests for GetSignupWelcomeContentQueryHandler — verifies localization (en/ar) and the
/// content mode governance (DB setting takes priority; config is the legacy fallback).
/// Repositories + IConfiguration are substituted.
/// </summary>
public class GetSignupWelcomeContentQueryHandlerTests
{
    private readonly ISignupWelcomeContentRepository _welcomeRepo =
        Substitute.For<ISignupWelcomeContentRepository>();
    private readonly ISignupTrustMarkRepository _trustMarkRepo =
        Substitute.For<ISignupTrustMarkRepository>();
    private readonly ISignupCustomerLogoRepository _logoRepo =
        Substitute.For<ISignupCustomerLogoRepository>();
    private readonly ISignupContentSettingsRepository _settingsRepo =
        Substitute.For<ISignupContentSettingsRepository>();

    private static SignupWelcomeContent BuildContent() =>
        new()
        {
            Id = Guid.NewGuid(),
            Key = "default",
            HeadlineEn = "Build your SCRIPE workspace",
            HeadlineAr = "أنشئ مساحة عمل SCRIPE",
            SubcopyEn = "One platform for your whole operation.",
            SubcopyAr = "منصة واحدة لإدارة عملك بالكامل.",
            CtaLabelEn = "Get started",
            CtaLabelAr = "ابدأ الآن",
            TrustedByCount = 2400,
            TrustedByLabelEn = "teams run on SCRIPE",
            TrustedByLabelAr = "فريق يعتمد على SCRIPE",
            IsActive = true,
        };

    private GetSignupWelcomeContentQueryHandler BuildSut(string? configMode, string? dbMode = null)
    {
        var configValues = configMode is null
            ? new Dictionary<string, string?>()
            : new Dictionary<string, string?>
            {
                [GetSignupWelcomeContentQueryHandler.ModeConfigKey] = configMode,
            };

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(configValues).Build();

        if (dbMode is not null)
        {
            _settingsRepo
                .GetDefaultAsync(Arg.Any<CancellationToken>())
                .Returns(new SignupContentSettings { Key = "default", ContentMode = dbMode });
        }
        else
        {
            _settingsRepo
                .GetDefaultAsync(Arg.Any<CancellationToken>())
                .Returns((SignupContentSettings?)null);
        }

        return new GetSignupWelcomeContentQueryHandler(
            _welcomeRepo,
            _trustMarkRepo,
            _logoRepo,
            _settingsRepo,
            configuration
        );
    }

    [Fact]
    public async Task Handle_NoActiveContent_ReturnsFailure()
    {
        _welcomeRepo
            .GetActiveAsync(Arg.Any<CancellationToken>())
            .Returns((SignupWelcomeContent?)null);

        var result = await BuildSut("Seeded")
            .Handle(new GetSignupWelcomeContentQuery("en"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("signup.welcome.not_found");
    }

    [Fact]
    public async Task Handle_EnglishLang_ReturnsEnglishCopy()
    {
        _welcomeRepo.GetActiveAsync(Arg.Any<CancellationToken>()).Returns(BuildContent());
        _trustMarkRepo
            .GetActiveAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(new List<SignupTrustMark>());
        _logoRepo
            .GetActiveAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(new List<SignupCustomerLogo>());

        var result = await BuildSut("Seeded")
            .Handle(new GetSignupWelcomeContentQuery("en"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Headline.Should().Be("Build your SCRIPE workspace");
        result.Value.CtaLabel.Should().Be("Get started");
        result.Value.TrustedByCount.Should().Be(2400);
        result.Value.TrustedByLabel.Should().Be("teams run on SCRIPE");
    }

    [Fact]
    public async Task Handle_ArabicLang_ReturnsArabicCopy()
    {
        var mark = new SignupTrustMark
        {
            Key = "soc2",
            Kind = TrustMarkKind.Compliance,
            LabelEn = "SOC 2 Type II",
            LabelAr = "اعتماد SOC 2 من النوع الثاني",
            IconKey = "shield-check",
            IsActive = true,
        };
        _welcomeRepo.GetActiveAsync(Arg.Any<CancellationToken>()).Returns(BuildContent());
        _trustMarkRepo
            .GetActiveAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(new List<SignupTrustMark> { mark });
        _logoRepo
            .GetActiveAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(new List<SignupCustomerLogo>());

        var result = await BuildSut("Seeded")
            .Handle(new GetSignupWelcomeContentQuery("ar"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Headline.Should().Be("أنشئ مساحة عمل SCRIPE");
        result.Value.CtaLabel.Should().Be("ابدأ الآن");
        var dto = result.Value.TrustMarks.Single();
        dto.Label.Should().Be("اعتماد SOC 2 من النوع الثاني");
        dto.Kind.Should().Be("Compliance");
        dto.IconKey.Should().Be("shield-check");
    }

    [Fact]
    public async Task Handle_SeededMode_RequestsAllActive_NotRealDataOnly()
    {
        _welcomeRepo.GetActiveAsync(Arg.Any<CancellationToken>()).Returns(BuildContent());
        _trustMarkRepo
            .GetActiveAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(new List<SignupTrustMark>());
        _logoRepo
            .GetActiveAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(new List<SignupCustomerLogo>());

        await BuildSut(configMode: "Seeded")
            .Handle(new GetSignupWelcomeContentQuery("en"), CancellationToken.None);

        await _trustMarkRepo.Received(1).GetActiveAsync(false, Arg.Any<CancellationToken>());
        await _logoRepo.Received(1).GetActiveAsync(false, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_UnsetMode_DefaultsToSeeded()
    {
        _welcomeRepo.GetActiveAsync(Arg.Any<CancellationToken>()).Returns(BuildContent());
        _trustMarkRepo
            .GetActiveAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(new List<SignupTrustMark>());
        _logoRepo
            .GetActiveAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(new List<SignupCustomerLogo>());

        await BuildSut(configMode: null)
            .Handle(new GetSignupWelcomeContentQuery("en"), CancellationToken.None);

        await _trustMarkRepo.Received(1).GetActiveAsync(false, Arg.Any<CancellationToken>());
        await _logoRepo.Received(1).GetActiveAsync(false, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_LiveMode_RequestsRealDataOnly()
    {
        _welcomeRepo.GetActiveAsync(Arg.Any<CancellationToken>()).Returns(BuildContent());
        _trustMarkRepo
            .GetActiveAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(new List<SignupTrustMark>());
        _logoRepo
            .GetActiveAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(new List<SignupCustomerLogo>());

        await BuildSut(configMode: null, dbMode: "Live")
            .Handle(new GetSignupWelcomeContentQuery("en"), CancellationToken.None);

        await _trustMarkRepo.Received(1).GetActiveAsync(true, Arg.Any<CancellationToken>());
        await _logoRepo.Received(1).GetActiveAsync(true, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_DbModeTakesPriorityOverConfig()
    {
        _welcomeRepo.GetActiveAsync(Arg.Any<CancellationToken>()).Returns(BuildContent());
        _trustMarkRepo
            .GetActiveAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(new List<SignupTrustMark>());
        _logoRepo
            .GetActiveAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(new List<SignupCustomerLogo>());

        // Config says "Seeded" but DB says "Live" — DB wins.
        await BuildSut(configMode: "Seeded", dbMode: "Live")
            .Handle(new GetSignupWelcomeContentQuery("en"), CancellationToken.None);

        await _trustMarkRepo.Received(1).GetActiveAsync(true, Arg.Any<CancellationToken>());
        await _logoRepo.Received(1).GetActiveAsync(true, Arg.Any<CancellationToken>());
    }
}
