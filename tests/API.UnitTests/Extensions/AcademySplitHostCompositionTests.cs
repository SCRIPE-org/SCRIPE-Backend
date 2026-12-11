using Academy.Application.Abstractions;
using Academy.Application.Commands;
using Academy.Application.DTOs;
using Academy.Application.Queries;
using Academy.Application.Security;
using Academy.Infrastructure.DataExchange;
using API.Controllers;
using API.Extensions;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Commercial;
using Core.Application.Abstractions.Personnel;
using Core.Application.Abstractions.Sports;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Application.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace API.UnitTests.Extensions;

/// <summary>
/// Verifies that the Academy module composes, resolves all enrollment/group/session/receivables
/// handlers and controllers cleanly in split-host deployments without Hrms, CatalogPricing,
/// Finance, Venue, or CRM loaded, falling back transparently to PartyKernel personnel lookup.
/// </summary>
public sealed class AcademySplitHostCompositionTests : IDisposable
{
    private readonly string? _prevModuleName = Environment.GetEnvironmentVariable("MODULE_NAME");

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("MODULE_NAME", _prevModuleName);
    }

    [Fact]
    public void RegisterModules_AcademyWithoutHrmsCatalogPricingFinance_DoesNotThrowStartupFatal()
    {
        var builder = CreateConfiguredBuilder(
            "Academy",
            [
                "Identity",
                "Entitlements",
                "CustomFields",
                "Media",
                "Communication",
                "PartyKernel",
                "OrganizationCore",
                "SportsCore",
                "Academy",
            ]
        );

        var act = () => builder.RegisterModules();

        act.Should().NotThrow();
    }

    [Fact]
    public void RegisterModules_AcademyWithoutHrmsCatalogPricingFinance_ResolvesDiCleanlyAndUsesPartyKernelFallback()
    {
        using var sp = BuildSplitHostProvider(
            "Academy",
            [
                "Identity",
                "Entitlements",
                "CustomFields",
                "Media",
                "Communication",
                "PartyKernel",
                "OrganizationCore",
                "SportsCore",
                "Academy",
            ]
        );
        using var scope = sp.CreateScope();
        var provider = scope.ServiceProvider;

        var personnelReader = provider.GetRequiredService<IPersonnelDirectoryReader>();
        personnelReader.Should().BeOfType<CompositePersonnelDirectoryReader>();

        var sources = provider.GetServices<IPersonnelDirectorySource>().ToList();
        sources.Should().ContainSingle(s => s.Source == PersonnelSource.PartyKernel);
        sources.Should().NotContain(s => s.Source == PersonnelSource.Hrms);

        provider.GetService<IStaffReader>().Should().BeNull();
        provider.GetService<ICatalogPricingContract>().Should().BeNull();
        provider.GetService<IFinanceContract>().Should().BeNull();
        provider.GetRequiredService<ICommercialCapabilityResolver>().Should().NotBeNull();
        provider.GetRequiredService<ISportsCoreContract>().Should().NotBeNull();

        provider
            .GetRequiredService<
                IRequestHandler<CreateGovernedEnrollmentCommand, Result<EnrollmentDto>>
            >()
            .Should()
            .NotBeNull();
        provider
            .GetRequiredService<
                IRequestHandler<HandoffEnrollmentToFinanceCommand, Result<EnrollmentDto>>
            >()
            .Should()
            .NotBeNull();
        provider
            .GetRequiredService<
                IRequestHandler<ConfirmEnrollmentExternalSettlementCommand, Result<EnrollmentDto>>
            >()
            .Should()
            .NotBeNull();
        provider
            .GetRequiredService<IRequestHandler<ActivateEnrollmentCommand, Result<EnrollmentDto>>>()
            .Should()
            .NotBeNull();
        provider
            .GetRequiredService<IRequestHandler<AssignGroupCoachCommand, Result<GroupCoachDto>>>()
            .Should()
            .NotBeNull();
        provider
            .GetRequiredService<
                IRequestHandler<GetAvailableCoachesQuery, Result<IReadOnlyList<AvailableCoachDto>>>
            >()
            .Should()
            .NotBeNull();
        provider
            .GetRequiredService<
                IRequestHandler<
                    GetAcademyFeesReceivablesQuery,
                    Result<AcademyFeesReceivablesResponse>
                >
            >()
            .Should()
            .NotBeNull();

        provider.GetRequiredService<IAcademyAssignmentScopeGuard>().Should().NotBeNull();
        provider.GetRequiredService<ISessionLifecycleNotificationService>().Should().NotBeNull();
        provider
            .GetServices<IEntityDataExchangeProvider>()
            .Should()
            .Contain(p => p.GetType() == typeof(AcademyFeesReceivableDataExchangeProvider));

        ActivatorUtilities
            .CreateInstance<AcademyEnrollmentsController>(provider)
            .Should()
            .NotBeNull();
        ActivatorUtilities.CreateInstance<AcademyGroupsController>(provider).Should().NotBeNull();
        ActivatorUtilities.CreateInstance<AcademyFinanceController>(provider).Should().NotBeNull();
    }

    [Fact]
    public void RegisterModules_AcademyWithHrmsAndPartyKernel_RegistersBothPersonnelSources()
    {
        using var sp = BuildSplitHostProvider(
            "AcademyFull",
            [
                "Identity",
                "Entitlements",
                "CustomFields",
                "Media",
                "Communication",
                "PartyKernel",
                "OrganizationCore",
                "SportsCore",
                "Hrms",
                "Academy",
            ]
        );
        using var scope = sp.CreateScope();
        var provider = scope.ServiceProvider;

        var sources = provider.GetServices<IPersonnelDirectorySource>().ToList();
        sources.Should().Contain(s => s.Source == PersonnelSource.Hrms);
        sources.Should().Contain(s => s.Source == PersonnelSource.PartyKernel);

        var reader = provider.GetRequiredService<IPersonnelDirectoryReader>();
        reader.Should().BeOfType<CompositePersonnelDirectoryReader>();
        provider.GetService<IStaffReader>().Should().NotBeNull();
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
