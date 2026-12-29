using API.Controllers;
using API.Controllers.CatalogPricing;
using API.Extensions;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using CatalogPricing.Application.Authorization;
using CatalogPricing.Application.Commands;
using CatalogPricing.Application.DTOs;
using Contacts.Application.Commands;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Sports;
using Core.Application.Common;
using Core.Application.Events;
using Core.Domain.Events;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Services;
using Entitlements.Infrastructure.Services;
using Finance.Application.Authorization;
using Finance.Application.Commands;
using Integrations.Application.Abstractions;
using Integrations.Application.Commands;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace API.UnitTests.Extensions;

public sealed class ModuleRegistrationSplitHostTests : IDisposable
{
    private readonly string? _prevModuleName = Environment.GetEnvironmentVariable("MODULE_NAME");

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("MODULE_NAME", _prevModuleName);
    }

    [Theory]
    [InlineData("CatalogPricing")]
    [InlineData("Finance")]
    public void DynamicModuleName_FallbackForCommercialModules_ActivatesHorizontalFoundationsOnly(
        string moduleName
    )
    {
        var emptyConfig = new ConfigurationBuilder().Build();
        var dynamicName = new DynamicModuleName(moduleName, emptyConfig);

        dynamicName.Equals(moduleName, StringComparison.OrdinalIgnoreCase).Should().BeTrue();
        dynamicName.Equals("Contacts", StringComparison.OrdinalIgnoreCase).Should().BeTrue();
        dynamicName
            .Equals("OrganizationCore", StringComparison.OrdinalIgnoreCase)
            .Should()
            .BeTrue();

        dynamicName.Equals("Venue", StringComparison.OrdinalIgnoreCase).Should().BeFalse();
        dynamicName.Equals("Academy", StringComparison.OrdinalIgnoreCase).Should().BeFalse();
        dynamicName.Equals("Hrms", StringComparison.OrdinalIgnoreCase).Should().BeFalse();
        dynamicName.Equals("SportsCore", StringComparison.OrdinalIgnoreCase).Should().BeFalse();
        if (moduleName.Equals("Finance", StringComparison.OrdinalIgnoreCase))
        {
            dynamicName
                .Equals("CatalogPricing", StringComparison.OrdinalIgnoreCase)
                .Should()
                .BeFalse();
        }
    }

    [Theory]
    [InlineData("Academy", "SportsCore")]
    [InlineData("Finance", "OrganizationCore")]
    [InlineData("CatalogPricing", "Contacts")]
    public void UnconfiguredCompositeRole_LoadsFoundationAndReportsServerRole(
        string role,
        string foundation
    )
    {
        var builder = CreateConfiguredBuilder(role, []);
        var modules = new DynamicModuleName(role, builder.Configuration);
        modules.Equals(foundation, StringComparison.OrdinalIgnoreCase).Should().BeTrue();
        modules.Equals("Venue", StringComparison.OrdinalIgnoreCase).Should().BeFalse();
        var options = new ArchitectureOptions { Mode = "Microservice" };
        options.GetEffectiveMode(builder.Configuration).Should().Be(ArchitectureMode.ServerRole);
        builder.RegisterModules();
    }

    [Theory]
    [InlineData("CRM", "Contacts")]
    [InlineData("Hrms", "OrganizationCore")]
    public void UnconfiguredRole_MissingRequiredFoundation_StillRejectsStartup(
        string role,
        string missing
    )
    {
        var builder = CreateConfiguredBuilder(role, []);
        var modules = new DynamicModuleName(role, builder.Configuration);
        modules.Equals(missing, StringComparison.OrdinalIgnoreCase).Should().BeFalse();
        var register = () => builder.RegisterModules();
        register.Should().Throw<InvalidOperationException>().WithMessage($"*{missing}*");
    }

    [Fact]
    public void IntegrationsAloneResolvesHttpFeatureChecker()
    {
        using var host = BuildSplitHostProvider("Integrations", ["Integrations"]);
        using var scope = host.CreateScope();

        scope
            .ServiceProvider.GetRequiredService<IFeatureChecker>()
            .Should()
            .BeOfType<HttpFeatureChecker>();
    }

    [Fact]
    public void IntegrationsWithEntitlementsResolvesLocalFeatureChecker()
    {
        using var host = BuildSplitHostProvider("Integrations", ["Integrations", "Entitlements"]);
        using var scope = host.CreateScope();

        scope
            .ServiceProvider.GetRequiredService<IFeatureChecker>()
            .Should()
            .BeOfType<FeatureChecker>();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EntitlementsHostRegistersApiKeyCreationOnlyWithIntegrations(
        bool includeIntegrations
    )
    {
        string[] modules = includeIntegrations
            ? ["Entitlements", "Integrations"]
            : ["Entitlements"];
        using var host = BuildSplitHostProvider("Entitlements", modules);
        var registry = host.GetRequiredService<IServiceProviderIsService>();

        registry
            .IsService(typeof(IRequestHandler<CreateApiKeyCommand, Result<CreateApiKeyResult>>))
            .Should()
            .Be(includeIntegrations);
        registry.IsService(typeof(IIntegrationsUnitOfWork)).Should().Be(includeIntegrations);
    }

    [Fact]
    public void RegisterModules_ContactsAlone_ResolvesContactUpdateWithoutIdentityReaders()
    {
        using var host = BuildSplitHostProvider("Contacts", ["Contacts"]);
        using var scope = host.CreateScope();
        var provider = scope.ServiceProvider;

        provider.GetService<IUserReader>().Should().BeNull();
        provider.GetService<ICustomerAccountReader>().Should().BeNull();
        provider.GetRequiredService<IContactReader>().Should().NotBeNull();
        provider.GetRequiredService<IContactsContract>().Should().NotBeNull();
        provider
            .GetRequiredService<IRequestHandler<UpdateContactCommand, Result>>()
            .Should()
            .NotBeNull();
    }

    [Fact]
    public void RegisterModules_CatalogPricingWithoutVenueOrFinance_ResolvesDiCleanly()
    {
        using var sp = BuildSplitHostProvider(
            "CatalogPricing",
            [
                "Identity",
                "Entitlements",
                "CustomFields",
                "Media",
                "Communication",
                "Contacts",
                "OrganizationCore",
                "CatalogPricing",
            ]
        );
        using var scope = sp.CreateScope();
        var provider = scope.ServiceProvider;

        provider.GetRequiredService<ICatalogPricingContract>().Should().NotBeNull();
        provider.GetRequiredService<IPriceSnapshotCaptureService>().Should().NotBeNull();
        provider.GetRequiredService<IPriceSnapshotFinanceReader>().Should().NotBeNull();
        provider.GetRequiredService<CatalogPricingOperationalScopeGuard>().Should().NotBeNull();
        provider
            .GetRequiredService<
                IRequestHandler<CalculatePriceQuoteCommand, Result<PriceQuoteResponse>>
            >()
            .Should()
            .NotBeNull();
        provider
            .GetRequiredService<IRequestHandler<CreateOfferingCommand, Result<OfferingResponse>>>()
            .Should()
            .NotBeNull();
        ActivatorUtilities.CreateInstance<OfferingsController>(provider).Should().NotBeNull();

        provider.GetService<IFinanceContract>().Should().BeNull();
        provider.GetService<IFacilityResourceProfileReader>().Should().BeNull();
        provider.GetService<ISportsCoreContract>().Should().BeNull();
        provider.GetService<IStaffReader>().Should().BeNull();
    }

    [Fact]
    public void RegisterModules_FinanceWithoutCatalogPricingOrVenue_ResolvesDiCleanly()
    {
        using var sp = BuildSplitHostProvider(
            "Finance",
            [
                "Identity",
                "Entitlements",
                "CustomFields",
                "Media",
                "Communication",
                "Contacts",
                "OrganizationCore",
                "Finance",
            ]
        );
        using var scope = sp.CreateScope();
        var provider = scope.ServiceProvider;

        provider.GetRequiredService<IFinanceContract>().Should().NotBeNull();
        provider.GetRequiredService<IFinanceReservationSummaryReader>().Should().NotBeNull();
        provider.GetRequiredService<FinanceOperationalScopeGuard>().Should().NotBeNull();
        provider
            .GetRequiredService<IRequestHandler<IssueCustomerInvoiceCommand, Result<string>>>()
            .Should()
            .NotBeNull();
        provider
            .GetServices<
                INotificationHandler<
                    DomainEventNotification<ReservationCommercialSnapshotBoundEvent>
                >
            >()
            .Should()
            .NotBeEmpty();
        provider
            .GetServices<
                INotificationHandler<
                    DomainEventNotification<ReservationCommercialSnapshotChangedEvent>
                >
            >()
            .Should()
            .NotBeEmpty();
        ActivatorUtilities
            .CreateInstance<CustomerInvoicesController>(provider)
            .Should()
            .NotBeNull();

        provider.GetService<IPriceSnapshotFinanceReader>().Should().BeNull();
        provider.GetService<ICatalogPricingContract>().Should().BeNull();
        provider.GetService<IFacilityResourceProfileReader>().Should().BeNull();
        provider.GetService<ISportsCoreContract>().Should().BeNull();
        provider.GetService<IStaffReader>().Should().BeNull();
    }

    [Fact]
    public void RegisterModules_CatalogPricingAndFinanceWithoutVenue_ResolvesDiCleanly()
    {
        using var sp = BuildSplitHostProvider(
            "CommercialSuite",
            [
                "Identity",
                "Entitlements",
                "CustomFields",
                "Media",
                "Communication",
                "Contacts",
                "OrganizationCore",
                "CatalogPricing",
                "Finance",
            ]
        );
        using var scope = sp.CreateScope();
        var provider = scope.ServiceProvider;

        provider.GetRequiredService<ICatalogPricingContract>().Should().NotBeNull();
        provider.GetRequiredService<IPriceSnapshotFinanceReader>().Should().NotBeNull();
        provider.GetRequiredService<IFinanceContract>().Should().NotBeNull();
        provider.GetRequiredService<CatalogPricingOperationalScopeGuard>().Should().NotBeNull();
        provider.GetRequiredService<FinanceOperationalScopeGuard>().Should().NotBeNull();
        provider
            .GetRequiredService<
                IRequestHandler<CalculatePriceQuoteCommand, Result<PriceQuoteResponse>>
            >()
            .Should()
            .NotBeNull();
        provider
            .GetRequiredService<IRequestHandler<IssueCustomerInvoiceCommand, Result<string>>>()
            .Should()
            .NotBeNull();
        ActivatorUtilities.CreateInstance<OfferingsController>(provider).Should().NotBeNull();
        ActivatorUtilities
            .CreateInstance<CustomerInvoicesController>(provider)
            .Should()
            .NotBeNull();

        provider.GetService<IFacilityResourceProfileReader>().Should().BeNull();
        provider.GetService<ISportsCoreContract>().Should().BeNull();
        provider.GetService<IStaffReader>().Should().BeNull();
    }

    [Fact]
    public void RegisterModules_AcademyWithoutHrmsCatalogPricingOrFinance_DoesNotThrowStartupFatal()
    {
        var builder = CreateConfiguredBuilder(
            "Academy",
            ["Contacts", "OrganizationCore", "SportsCore", "Academy"]
        );

        var act = () => builder.RegisterModules();

        act.Should().NotThrow();
    }

    [Theory]
    [MemberData(nameof(EssentialGuardCases))]
    public void RegisterModules_EssentialDependencyMissing_StillThrowsFatalStartupGuard(
        string roleName,
        string[] services,
        string expectedMessageFragment
    )
    {
        var builder = CreateConfiguredBuilder(roleName, services);

        var act = () => builder.RegisterModules();

        act.Should().Throw<InvalidOperationException>().WithMessage($"*{expectedMessageFragment}*");
    }

    public static TheoryData<string, string[], string> EssentialGuardCases() =>
        new()
        {
            {
                "Identity",
                ["Identity"],
                "Identity and CustomFields modules must be deployed together"
            },
            {
                "CustomFields",
                ["Identity", "CustomFields"],
                "CustomFields module is active but Media is not"
            },
            {
                "Venue",
                ["Venue", "OrganizationCore"],
                "Venue module is active but Contacts is not"
            },
            {
                "Venue",
                ["Venue", "Contacts"],
                "Venue module is active but OrganizationCore is not"
            },
            { "CRM", ["CRM"], "CRM module is active but Contacts is not" },
            {
                "Academy",
                ["Academy", "SportsCore", "OrganizationCore"],
                "Academy module is active but Contacts is not"
            },
            {
                "Academy",
                ["Academy", "SportsCore", "Contacts"],
                "Academy module is active but OrganizationCore is not"
            },
            { "Hrms", ["Hrms"], "Hrms module is active but OrganizationCore is not" },
        };

    private static ServiceProvider BuildSplitHostProvider(string roleName, string[] services)
    {
        var builder = CreateConfiguredBuilder(roleName, services);
        builder.RegisterCoreServices();
        builder.RegisterModules();
        builder.RegisterAdditionalServices();
        return builder.Services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateScopes = true }
        );
    }

    private static WebApplicationBuilder CreateConfiguredBuilder(string roleName, string[] services)
    {
        Environment.SetEnvironmentVariable("MODULE_NAME", roleName);

        var settings = new Dictionary<string, string?>
        {
            ["Database:Mode"] = "Single",
            ["Database:Provider"] = "PostgreSql",
            ["Database:ConnectionString"] =
                "Host=localhost;Port=5432;Database=SCRIPE_TEST;Username=postgres;Password=postgres;",
            ["Jwt:Secret"] = "test-jwt-secret-key-at-least-32-chars-long!",
            ["IdEncryption:Key"] = "test-id-encryption-key-at-least-32-chars!",
            ["Security:InternalApiKey"] = Convert.ToHexString(
                System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)
            ),
            ["Email:Provider"] = "Dev",
            ["Email:Mode"] = "Dev",
            ["BackgroundJobs:Enabled"] = "false",
            ["Cache:Mode"] = "Memory",
            ["EventBus:Provider"] = "InProcess",
        };
        for (var i = 0; i < services.Length; i++)
        {
            settings[$"Architecture:ServerRoles:{roleName}:Services:{i}"] = services[i];
        }

        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions { EnvironmentName = "Development", Args = [] }
        );
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection(settings);
        return builder;
    }
}
