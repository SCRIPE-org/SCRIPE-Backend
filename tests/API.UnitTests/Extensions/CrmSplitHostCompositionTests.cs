using API.Controllers.CRM;
using API.Extensions;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Commercial;
using Core.Application.Abstractions.Sports;
using Core.Application.Common;
using Core.Application.Localization;
using CRM.Application.Abstractions;
using CRM.Application.Commands.Settings;
using CRM.Application.DTOs.Leads;
using CRM.Application.DTOs.Opportunities;
using CRM.Application.DTOs.Settings;
using CRM.Application.Queries.Leads;
using CRM.Application.Queries.Opportunities;
using CRM.Application.Queries.Settings;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace API.UnitTests.Extensions;

/// <summary>
/// Verifies that the CRM module composes, resolves generic CRM workflows and HTTP controllers,
/// exposes capability flags, and fails closed on optional SportsCore operations in split-host
/// deployments without SportsCore, Venue, Academy, CatalogPricing, Finance, or Hrms loaded.
/// </summary>
public sealed class CrmSplitHostCompositionTests : IDisposable
{
    private readonly string? _prevModuleName = Environment.GetEnvironmentVariable("MODULE_NAME");

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("MODULE_NAME", _prevModuleName);
    }

    [Fact]
    public void RegisterModules_CrmWithoutSportsCoreOrVerticalPeers_DoesNotThrowStartupFatal()
    {
        var builder = CreateConfiguredBuilder(
            "CRM",
            [
                "Identity",
                "Entitlements",
                "CustomFields",
                "Media",
                "Communication",
                "PartyKernel",
                "OrganizationCore",
                "CRM",
            ]
        );

        var act = () => builder.RegisterModules();

        act.Should().NotThrow();
    }

    [Fact]
    public async Task RegisterModules_CrmWithoutSportsCore_ResolvesDiCleanlyAndFailsClosedOnSportsOperations()
    {
        using var sp = BuildSplitHostProvider(
            "CRM",
            [
                "Identity",
                "Entitlements",
                "CustomFields",
                "Media",
                "Communication",
                "PartyKernel",
                "OrganizationCore",
                "CRM",
            ]
        );
        using var scope = sp.CreateScope();
        var provider = scope.ServiceProvider;

        provider.GetService<ISportsCoreContract>().Should().BeNull();
        provider.GetRequiredService<ICommercialCapabilityResolver>().Should().NotBeNull();

        var sportsContract = provider.GetRequiredService<ICrmSportsContract>();
        sportsContract.Should().NotBeNull();

        var activeSportsResult = await sportsContract.GetActiveSportsAsync();
        activeSportsResult.IsFailure.Should().BeTrue();
        activeSportsResult.Error.Type.Should().Be(ErrorType.Forbidden);
        activeSportsResult.Error.Code.Should().Be("crm.sportsCapabilityDisabled");

        var validSportResult = await sportsContract.IsSportValidAsync(Guid.NewGuid());
        validSportResult.IsFailure.Should().BeTrue();
        validSportResult.Error.Code.Should().Be("crm.sportsCapabilityDisabled");

        var profileResult = await sportsContract.GetOrCreateAthleteProfileAsync(
            Guid.NewGuid(),
            Guid.NewGuid()
        );
        profileResult.IsFailure.Should().BeTrue();
        profileResult.Error.Code.Should().Be("crm.sportsCapabilityDisabled");

        var participationsResult = await sportsContract.GetAthleteParticipationsAsync(
            Guid.NewGuid(),
            Guid.NewGuid()
        );
        participationsResult.IsFailure.Should().BeTrue();
        participationsResult.Error.Code.Should().Be("crm.sportsCapabilityDisabled");

        var localizer = provider.GetRequiredService<ILocalizer>();
        localizer["crm.sportsCapabilityDisabled"].Should().NotBe("crm.sportsCapabilityDisabled");

        // Generic CRM CQRS workflows resolve without SportsCore
        provider
            .GetRequiredService<
                IRequestHandler<GetCrmSettingsQuery, Result<CrmSettingsResponseDto>>
            >()
            .Should()
            .NotBeNull();
        provider
            .GetRequiredService<
                IRequestHandler<UpdateCrmTenantSettingsCommand, Result<CrmSettingsResponseDto>>
            >()
            .Should()
            .NotBeNull();
        provider
            .GetRequiredService<
                IRequestHandler<UpdateCrmUserPreferencesCommand, Result<CrmSettingsResponseDto>>
            >()
            .Should()
            .NotBeNull();
        provider
            .GetRequiredService<IRequestHandler<GetLeadsQuery, Result<PagedResult<CrmLeadDto>>>>()
            .Should()
            .NotBeNull();
        provider
            .GetRequiredService<
                IRequestHandler<GetOpportunitiesQuery, Result<PagedResult<CrmOpportunityDto>>>
            >()
            .Should()
            .NotBeNull();

        // All CRM HTTP controllers instantiate cleanly without SportsCore
        ActivatorUtilities.CreateInstance<SettingsController>(provider).Should().NotBeNull();
        ActivatorUtilities.CreateInstance<LeadsController>(provider).Should().NotBeNull();
        ActivatorUtilities.CreateInstance<OpportunitiesController>(provider).Should().NotBeNull();
        ActivatorUtilities.CreateInstance<AccountsController>(provider).Should().NotBeNull();
        ActivatorUtilities.CreateInstance<ContactsController>(provider).Should().NotBeNull();
        ActivatorUtilities.CreateInstance<ActivitiesController>(provider).Should().NotBeNull();
        ActivatorUtilities
            .CreateInstance<DealContactRolesController>(provider)
            .Should()
            .NotBeNull();
        ActivatorUtilities.CreateInstance<PipelinesController>(provider).Should().NotBeNull();
        ActivatorUtilities.CreateInstance<ReportsController>(provider).Should().NotBeNull();
    }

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
