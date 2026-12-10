using API.Controllers;
using API.Controllers.Venue;
using API.Extensions;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Sports;
using Core.Application.Common;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Venue.Application.Abstractions;
using Venue.Application.Commands;
using Venue.Application.Contracts;
using Venue.Application.DTOs;
using Venue.Application.Queries;

namespace API.UnitTests.Extensions;

/// <summary>
/// Verifies that the Venue module composes, resolves all booking/guest/contract handlers,
/// and serves HTTP controllers in split-host deployments without Finance, CatalogPricing,
/// SportsCore, Hrms, Academy, or CRM loaded.
/// </summary>
public sealed class VenueSplitHostCompositionTests : IDisposable
{
    private readonly string? _prevModuleName = Environment.GetEnvironmentVariable("MODULE_NAME");

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("MODULE_NAME", _prevModuleName);
    }

    [Fact]
    public void RegisterModules_VenueWithoutOptionalPeerCommercialOrSportsModules_DoesNotThrowStartupFatal()
    {
        var builder = CreateConfiguredBuilder(
            "Venue",
            [
                "Identity",
                "Entitlements",
                "CustomFields",
                "Media",
                "Communication",
                "PartyKernel",
                "OrganizationCore",
                "Venue",
            ]
        );

        var act = () => builder.RegisterModules();

        act.Should().NotThrow();
    }

    [Fact]
    public async Task RegisterModules_VenueWithoutFinanceCatalogPricingSportsCore_ResolvesDiCleanly()
    {
        using var sp = BuildSplitHostProvider(
            "Venue",
            [
                "Identity",
                "Entitlements",
                "CustomFields",
                "Media",
                "Communication",
                "PartyKernel",
                "OrganizationCore",
                "Venue",
            ]
        );
        using var scope = sp.CreateScope();
        var provider = scope.ServiceProvider;

        provider
            .GetRequiredService<
                IRequestHandler<ConfirmReservationCommand, Result<ConfirmReservationResult>>
            >()
            .Should()
            .NotBeNull();
        provider
            .GetRequiredService<
                IRequestHandler<
                    ConfirmReservationExternalSettlementCommand,
                    Result<ReservationResponse>
                >
            >()
            .Should()
            .NotBeNull();
        provider
            .GetRequiredService<
                IRequestHandler<
                    ChangeReservationResourceCommand,
                    Result<ReservationLifecycleActionResult>
                >
            >()
            .Should()
            .NotBeNull();
        provider
            .GetRequiredService<
                IRequestHandler<
                    RescheduleReservationCommand,
                    Result<ReservationLifecycleActionResult>
                >
            >()
            .Should()
            .NotBeNull();
        provider
            .GetRequiredService<
                IRequestHandler<ExchangeGuestSessionCommand, Result<ExchangeGuestSessionResponse>>
            >()
            .Should()
            .NotBeNull();
        provider
            .GetRequiredService<
                IRequestHandler<GetGuestReservationViewQuery, Result<GuestReservationResponse>>
            >()
            .Should()
            .NotBeNull();
        provider
            .GetRequiredService<
                IRequestHandler<GenerateGuestAccessCommand, Result<GenerateGuestAccessResponse>>
            >()
            .Should()
            .NotBeNull();
        provider
            .GetRequiredService<
                IRequestHandler<SendGuestLinkCommand, Result<SendGuestLinkResponse>>
            >()
            .Should()
            .NotBeNull();
        provider
            .GetRequiredService<IRequestHandler<RevokeGuestAccessCommand, Result<bool>>>()
            .Should()
            .NotBeNull();
        provider
            .GetRequiredService<
                IRequestHandler<GetGuestAccessStatusQuery, Result<GuestAccessStatusResponse>>
            >()
            .Should()
            .NotBeNull();

        var sportsContract = provider.GetRequiredService<IVenueSportsContract>();
        sportsContract.Should().NotBeNull();
        var sportsResult = await sportsContract.GetActiveSportsAsync();
        sportsResult.IsSuccess.Should().BeTrue();
        sportsResult.Value.Should().BeEmpty();

        provider.GetRequiredService<IFacilityResourceProfileReader>().Should().NotBeNull();
        ActivatorUtilities.CreateInstance<ReservationsController>(provider).Should().NotBeNull();
        ActivatorUtilities.CreateInstance<GuestBookingsController>(provider).Should().NotBeNull();

        provider.GetService<IPriceSnapshotCaptureService>().Should().BeNull();
        provider.GetService<IFinanceReservationSummaryReader>().Should().BeNull();
        provider.GetService<ISportsCoreContract>().Should().BeNull();
        provider.GetService<IStaffReader>().Should().BeNull();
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
