using System.Globalization;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Features.Webhooks.Queries;
using Core.Domain.Abstractions;
using Core.Infrastructure.Localization;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace API.IntegrationTests;

public class LocalizationTests
{
    [Theory]
    [InlineData("en", "Invalid Webhook ID")]
    [InlineData("ar", "معرّف اشتراك الويب هوك غير صالح")]
    public async Task SharedLocalizer_ShouldResolveInvalidWebhookId(
        string cultureName,
        string expectedTranslation
    )
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var environment = Substitute.For<IWebHostEnvironmentAccessor>();
        environment.ContentRootPath.Returns(AppContext.BaseDirectory);
        var factory = new JsonStringLocalizerFactory(
            cache,
            Options.Create(new JsonLocalizationOptions { ResourcesPath = "Resources", EnableHotReload = false }),
            NullLoggerFactory.Instance,
            NullLogger<JsonStringLocalizerFactory>.Instance,
            environment
        );
        var handler = new GetWebhookSubscriptionByIdQueryHandler(
            Substitute.For<IWebhookRepository>(),
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<ICurrentUser>(),
            new ScripeLocalizer(factory.CreateSharedLocalizer())
        );
        var original = CultureInfo.CurrentCulture;
        var originalUi = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = new CultureInfo(cultureName);
            var result = await handler.Handle(
                new GetWebhookSubscriptionByIdQuery("invalid-fixture"),
                CancellationToken.None
            );
            result.Error.Code.Should().Be("Webhook.InvalidId");
            result.Error.Message.Should().Be(expectedTranslation);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
            CultureInfo.CurrentUICulture = originalUi;
        }
    }

    [Theory]
    [InlineData("en", "entities.webhook", "Webhook")]
    [InlineData("ar", "entities.webhook", "اشتراك الويب هوك")]
    [InlineData("en", "entities.apiKey", "API key")]
    [InlineData("ar", "entities.apiKey", "مفتاح واجهة برمجة التطبيقات")]
    [InlineData("en", "auth.invalidCredentials", "Invalid username or password")]
    [InlineData("ar", "auth.invalidCredentials", "اسم المستخدم أو كلمة المرور غير صحيحة")]
    [InlineData(
        "en",
        "tenant.noSettingsForSystemSelectTenant",
        "System operators do not have tenant settings. Please select a specific tenant"
    )]
    [InlineData(
        "ar",
        "tenant.noSettingsForSystemSelectTenant",
        "مديرو النظام ليس لديهم إعدادات مستأجر. يرجى اختيار مستأجر محدد"
    )]
    public void SharedLocalizer_ShouldResolveLocalizedMessage(
        string cultureName,
        string resourceKey,
        string expectedTranslation
    )
    {
        // Arrange
        var cache = new MemoryCache(new MemoryCacheOptions());
        var options = new JsonLocalizationOptions
        {
            ResourcesPath = "Resources",
            DefaultCulture = "en",
            FallbackToParentCulture = true,
            EnableHotReload = false,
        };
        var ioptions = Options.Create(options);
        var loggerFactory = NullLoggerFactory.Instance;
        var logger = NullLogger<JsonStringLocalizerFactory>.Instance;

        var envAccessor = Substitute.For<IWebHostEnvironmentAccessor>();
        // Set ContentRootPath to the directory containing API assembly output
        var baseDir = AppContext.BaseDirectory;
        envAccessor.ContentRootPath.Returns(baseDir);

        var factory = new JsonStringLocalizerFactory(
            cache,
            ioptions,
            loggerFactory,
            logger,
            envAccessor
        );

        // Act
        var localizer = factory.CreateSharedLocalizer();

        // Save current culture so we can restore it
        var originalCulture = CultureInfo.CurrentCulture;
        var originalUiCulture = CultureInfo.CurrentUICulture;

        try
        {
            var culture = new CultureInfo(cultureName);
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;

            var localizedString = localizer[resourceKey];

            // Assert
            localizedString.ResourceNotFound.Should().BeFalse();
            localizedString.Value.Should().Be(expectedTranslation);
        }
        finally
        {
            // Restore
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
        }
    }

    [Fact]
    public void SharedLocalizer_ShouldResolveViaTier1_WhenSourceTreeNotAvailable()
    {
        // Arrange
        var cache = new MemoryCache(new MemoryCacheOptions());
        var options = new JsonLocalizationOptions
        {
            ResourcesPath = "Resources",
            DefaultCulture = "en",
            FallbackToParentCulture = true,
            EnableHotReload = false,
        };
        var ioptions = Options.Create(options);
        var loggerFactory = NullLoggerFactory.Instance;
        var logger = NullLogger<JsonStringLocalizerFactory>.Instance;

        var envAccessor = Substitute.For<IWebHostEnvironmentAccessor>();
        // Point ContentRootPath to a non-existent dummy directory to disable Tier 2 source search
        var dummyPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        envAccessor.ContentRootPath.Returns(dummyPath);

        var factory = new JsonStringLocalizerFactory(
            cache,
            ioptions,
            loggerFactory,
            logger,
            envAccessor
        );

        // Act
        var localizer = factory.CreateSharedLocalizer();

        var originalCulture = CultureInfo.CurrentCulture;
        var originalUiCulture = CultureInfo.CurrentUICulture;

        try
        {
            var culture = new CultureInfo("en");
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;

            var localizedString = localizer["auth.invalidCredentials"];

            // Assert
            // Since the dummy path doesn't exist, it must have resolved via AppContext.BaseDirectory (Tier 1)
            localizedString.ResourceNotFound.Should().BeFalse();
            localizedString.Value.Should().Be("Invalid username or password");
        }
        finally
        {
            // Restore
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
        }
    }

    [Fact]
    public void ModuleLocalizer_ShouldResolveViaTier2_WhenTier1NotAvailable()
    {
        // Arrange
        var cache = new MemoryCache(new MemoryCacheOptions());
        var options = new JsonLocalizationOptions
        {
            ResourcesPath = "Resources",
            DefaultCulture = "en",
            FallbackToParentCulture = true,
            EnableHotReload = false,
        };
        var ioptions = Options.Create(options);
        var loggerFactory = NullLoggerFactory.Instance;
        var logger = NullLogger<JsonStringLocalizerFactory>.Instance;

        // Set up temporary source tree
        var tempPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        var hostApiDir = Path.Combine(tempPath, "src", "Host", "API");
        var fakeModuleResourcesDir = Path.Combine(
            tempPath,
            "src",
            "Modules",
            "FakeModule",
            "FakeModule.Application",
            "Resources"
        );

        Directory.CreateDirectory(hostApiDir);
        Directory.CreateDirectory(fakeModuleResourcesDir);

        var jsonContent = "{\"test.key\": \"Hello Tier 2\"}";
        File.WriteAllText(Path.Combine(fakeModuleResourcesDir, "en.json"), jsonContent);

        var envAccessor = Substitute.For<IWebHostEnvironmentAccessor>();
        envAccessor.ContentRootPath.Returns(hostApiDir);

        var factory = new JsonStringLocalizerFactory(
            cache,
            ioptions,
            loggerFactory,
            logger,
            envAccessor
        );

        try
        {
            // Act
            // Using a unique fake assembly name so Tier 1 (AppContext.BaseDirectory) will not find it
            var localizer = factory.CreateModuleLocalizer("FakeModule.Application");

            var originalCulture = CultureInfo.CurrentCulture;
            var originalUiCulture = CultureInfo.CurrentUICulture;

            try
            {
                var culture = new CultureInfo("en");
                CultureInfo.CurrentCulture = culture;
                CultureInfo.CurrentUICulture = culture;

                var localizedString = localizer["test.key"];

                // Assert
                localizedString.ResourceNotFound.Should().BeFalse();
                localizedString.Value.Should().Be("Hello Tier 2");
            }
            finally
            {
                // Restore
                CultureInfo.CurrentCulture = originalCulture;
                CultureInfo.CurrentUICulture = originalUiCulture;
            }
        }
        finally
        {
            // Clean up temp directories
            try
            {
                Directory.Delete(tempPath, true);
            }
            catch
            {
                // Ignore cleanup errors
            }
        }
    }
}
