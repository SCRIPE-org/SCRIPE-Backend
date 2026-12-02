using System.Reflection;
using API.Extensions;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Communication.Infrastructure;
using Core.Application;
using Core.Application.Abstractions;
using Core.Domain.Events;
using Core.Infrastructure;
using Core.Infrastructure.Services;
using CustomFields.Infrastructure;
using Entitlements.Infrastructure;
using Identity.Application.Commands.Admin;
using Identity.Application.Commands.Signup;
using Identity.Application.DTOs.Auth;
using Identity.Application.EventHandlers;
using Identity.Infrastructure;
using Media.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using NSubstitute;

namespace API.IntegrationTests.BackgroundJobs;

/// <summary>
/// Verifies that the production monolith DI container injects a non-null <see cref="IEmailQueue"/>
/// into <see cref="CreateAdminCommandHandler"/>, <see cref="RegisterTenantSelfServiceCommandHandler"/>,
/// and <see cref="SignupCheckoutCompletedEventHandler"/>.
/// </summary>
public sealed class EmailPipelineDependencyInjectionIntegrationTests
{
    [Theory]
    [InlineData("Native", typeof(EmailQueue))]
    [InlineData("Hangfire", typeof(HangfireEmailQueue))]
    public void MonolithContainer_InjectsNonNullEmailQueue_IntoIdentityEmailHandlers(
        string backgroundJobsProvider,
        Type expectedQueueType
    )
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["BackgroundJobs:Enabled"] = "true",
                    ["BackgroundJobs:Provider"] = backgroundJobsProvider,
                    ["BackgroundJobs:Hangfire:UseInMemoryStorage"] = "true",
                    ["Database:Mode"] = "Single",
                    ["Database:Provider"] = "SqlServer",
                    ["Database:ConnectionString"] =
                        "Server=(localdb)\\MSSQLLocalDB;Database=ScripeEmailDiTests;Trusted_Connection=True;TrustServerCertificate=True;",
                    ["Cache:Mode"] = "Memory",
                    ["EventBus:Provider"] = "Memory",
                    ["DistributedLock:Provider"] = "Memory",
                    ["Jwt:Secret"] = "test-secret-key-minimum-32-characters",
                    ["Email:Mode"] = "Dev",
                    ["Email:Provider"] = "Dev",
                    ["Stripe:Enabled"] = "true",
                    ["PaymentGateways:DefaultGateway"] = "Stripe",
                }
            )
            .Build();

        var webHostEnv = Substitute.For<IWebHostEnvironment>();
        webHostEnv.EnvironmentName.Returns(Environments.Development);
        webHostEnv.ApplicationName.Returns("API.IntegrationTests");
        webHostEnv.ContentRootPath.Returns(Directory.GetCurrentDirectory());
        webHostEnv.ContentRootFileProvider.Returns(new NullFileProvider());

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton<IHostEnvironment>(webHostEnv);
        services.AddSingleton<IWebHostEnvironment>(webHostEnv);
        services.AddLogging();
        services.AddMemoryCache();
        services.AddHttpContextAccessor();
        services.AddSingleton<IDateTimeProvider, DateTimeProvider>();
        services.AddCoreInfrastructure(configuration);
        services.AddSignalRConfiguration();
        services.AddBackgroundJobsConfiguration(configuration);
        services.AddIdentityModule(configuration, webHostEnv);
        services.AddCommunicationModule(configuration, webHostEnv);
        services.AddEntitlementsModule(configuration);
        services.AddCustomFieldsModule(configuration);
        services.AddMediaModule(configuration);
        services.AddCoreApplication(
            configuration,
            typeof(ModuleRegistration),
            typeof(global::Identity.Application.DependencyInjection),
            typeof(global::Communication.Application.DependencyInjection),
            typeof(global::Entitlements.Application.DependencyInjection),
            typeof(global::Entitlements.Infrastructure.DependencyInjection),
            typeof(global::CustomFields.Application.DependencyInjection),
            typeof(global::Media.Application.DependencyInjection)
        );

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var sp = scope.ServiceProvider;

        var emailQueue = sp.GetRequiredService<IEmailQueue>();
        emailQueue.GetType().Should().Be(expectedQueueType);

        var createAdminHandler = sp.GetRequiredService<
            IRequestHandler<CreateAdminCommand, Core.Application.Common.Result<string>>
        >();
        createAdminHandler.Should().BeOfType<CreateAdminCommandHandler>();
        AssertNonNullEmailQueueField(createAdminHandler);

        var registerSelfServiceHandler = sp.GetRequiredService<
            IRequestHandler<
                RegisterTenantSelfServiceCommand,
                Core.Application.Common.Result<SelfServiceSignupResult>
            >
        >();
        registerSelfServiceHandler.Should().BeOfType<RegisterTenantSelfServiceCommandHandler>();
        AssertNonNullEmailQueueField(registerSelfServiceHandler);

        var checkoutCompletedHandlers = sp.GetServices<
            INotificationHandler<SignupCheckoutCompletedEvent>
        >()
            .OfType<SignupCheckoutCompletedEventHandler>()
            .ToList();
        checkoutCompletedHandlers.Should().ContainSingle();
        AssertNonNullEmailQueueField(checkoutCompletedHandlers[0]);
    }

    private static void AssertNonNullEmailQueueField(object handler)
    {
        var field = handler
            .GetType()
            .GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .FirstOrDefault(f => f.FieldType == typeof(IEmailQueue));

        field
            .Should()
            .NotBeNull($"Expected {handler.GetType().Name} to declare an IEmailQueue field.");
        var value = field!.GetValue(handler);
        value
            .Should()
            .NotBeNull(
                $"Expected DI to inject non-null IEmailQueue into {handler.GetType().Name}."
            );
    }
}
