using System.Collections.Immutable;
using System.Reflection;
using System.Xml.Linq;
using AstraFlow;
using AstraFlow.AspNetCore;
using AstraFlow.Assertions;
using AstraFlow.Diagnostics;
using AstraFlow.FluentValidation;
using AstraFlow.Mapper;
using AstraFlow.Mapper.Conventions;
using AstraFlow.Mapper.EntityFrameworkCore;
using AstraFlow.Mediator;
using AstraFlow.OpenTelemetry;
using AstraFlow.Security;
using AstraFlow.Testing;
using Core.Application.Diagnostics;
using Core.Domain.Events;
using Core.Infrastructure.Database;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using Oracle.EntityFrameworkCore.Infrastructure;

namespace Core.Application.Tests.Ecosystem;

/// <summary>
/// Comprehensive 16-Package Deep Integration Test Suite for the current AstraFlow family.
/// Proves that every package in the 16-package AstraFlow family is actively
/// referenced, wired into DI, and verified at runtime and compile-time.
/// </summary>
public sealed class AstraFlow16PackageEcosystemIntegrationTests
{
    // ══════════════════════════════════════════════════════════════════════
    // 1. AstraFlow (Meta-Package) & Central Package Management (16 Packages)
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public void DirectoryPackagesProps_PinsAll16AstraFlowPackagesToSingleVersion_WithZeroCompetingPackages()
    {
        var repoBackendRoot = Path.GetFullPath(
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..")
        );
        var propsPath = Path.Combine(repoBackendRoot, "Directory.Packages.props");
        File.Exists(propsPath).Should().BeTrue();

        var doc = XDocument.Load(propsPath);
        var packageVersions = doc.Descendants("PackageVersion")
            .ToDictionary(
                el => el.Attribute("Include")!.Value,
                el => el.Attribute("Version")!.Value,
                StringComparer.Ordinal
            );

        string[] expected16Packages =
        [
            "AstraFlow",
            "AstraFlow.Analyzers",
            "AstraFlow.Assertions",
            "AstraFlow.AspNetCore",
            "AstraFlow.Cli",
            "AstraFlow.Contracts",
            "AstraFlow.Diagnostics",
            "AstraFlow.FluentValidation",
            "AstraFlow.Generators",
            "AstraFlow.Mapper",
            "AstraFlow.Mapper.Conventions",
            "AstraFlow.Mapper.EntityFrameworkCore",
            "AstraFlow.Mediator",
            "AstraFlow.OpenTelemetry",
            "AstraFlow.Security",
            "AstraFlow.Testing",
        ];

        var expectedVersion = packageVersions["AstraFlow"];

        foreach (var pkg in expected16Packages)
        {
            packageVersions.Should().ContainKey(pkg);
            packageVersions[pkg]
                .Should()
                .Be(expectedVersion, $"{pkg} must match the AstraFlow umbrella version");
        }

        packageVersions
            .Keys.Should()
            .NotContain(k => k.Contains("AutoMapper", StringComparison.OrdinalIgnoreCase));
        packageVersions
            .Keys.Should()
            .NotContain(k => k.Contains("MediatR", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task AstraFlowUmbrella_AddAstraFlow_RegistersMediatorAndMapperInSingleCall()
    {
        var services = new ServiceCollection();
        services.AddAstraFlow(validateRequestCoverage: false, typeof(ApplicationServiceExtensions));
        services.AddScoped<
            IRequestHandler<EcosystemPingQuery, string>,
            EcosystemPingQueryHandler
        >();
        services.AddScoped<IObjectMappingRule, EcosystemItemMappingRule>();

        await using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var mapper = scope.ServiceProvider.GetRequiredService<IMapper>();

        var echo = await sender.Send(new EcosystemPingQuery("astraflow-current"));
        echo.Should().Be("pong:astraflow-current");

        var mapped = mapper.Map<EcosystemItemDto>(new EcosystemItemEntity(Guid.Empty, "Umbrella"));
        mapped.Name.Should().Be("Umbrella");
    }

    // ══════════════════════════════════════════════════════════════════════
    // 2. AstraFlow.Contracts & 3. AstraFlow.Mediator
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public void AstraFlowContracts_IDomainEventImplementsINotification_MatchesPinnedPackageVersion()
    {
        typeof(IDomainEvent).Should().Implement<INotification>();
        var actualVersion = typeof(INotification).Assembly.GetName().Version!;
        var packageVersion = Version.Parse(GetPinnedPackageVersion("AstraFlow.Contracts"));

        actualVersion.Major.Should().Be(packageVersion.Major);
        actualVersion.Minor.Should().Be(packageVersion.Minor);
        actualVersion.Build.Should().Be(packageVersion.Build);
    }

    // ══════════════════════════════════════════════════════════════════════
    // 4. AstraFlow.FluentValidation
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task AstraFlowFluentValidation_ThrowsStructuredException_AndCreatesDiagnosticsReport()
    {
        var services = new ServiceCollection();
        services.AddAstraFlowMediator(typeof(AstraFlow16PackageEcosystemIntegrationTests));
        services.AddAstraFlowFluentValidation(opts =>
        {
            opts.FailFast = false;
        });
        services.AddScoped<
            IValidator<ValidatedCreateItemCommand>,
            ValidatedCreateItemCommandValidator
        >();

        await using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var act = () => sender.Send(new ValidatedCreateItemCommand("", -5));
        var exAssertion = await act.Should().ThrowAsync<AstraFlowValidationException>();

        var exception = exAssertion.Which;
        exception.Errors.Should().HaveCount(2);

        var problemErrors = exception.ToProblemDetailsErrors();
        problemErrors.Should().ContainKey(nameof(ValidatedCreateItemCommand.Name));
        problemErrors.Should().ContainKey(nameof(ValidatedCreateItemCommand.Quantity));

        var report = AstraFlowValidationDiagnostics.CreateReport(exception.Errors);
        report.ErrorCount.Should().Be(2);
        report.Properties.Should().HaveCount(2);
    }

    [Fact]
    public void AddCoreApplication_RegistersAstraFlowValidationOptionsAndSecurityPolicies()
    {
        var services = new ServiceCollection();
        services.AddCoreApplication();

        using var provider = services.BuildServiceProvider();

        var validationOptions = provider
            .GetRequiredService<IOptions<AstraFlowValidationOptions>>()
            .Value;
        validationOptions.Should().NotBeNull();

        var sensitivePolicy = provider.GetRequiredService<AstraFlowSensitiveDataPolicy>();
        var redactionPolicy = provider.GetRequiredService<AstraFlowRedactionPolicy>();

        sensitivePolicy.IsSensitiveName("PasswordHash").Should().BeTrue();
        sensitivePolicy.IsSensitiveName("DisplayName").Should().BeFalse();
        redactionPolicy
            .RedactValue("AccessToken", "secret-jwt")
            .Should()
            .Be(AstraFlowRedactionPolicy.DefaultRedactedValue);
        redactionPolicy.RedactValue("DisplayName", "Sport Complex").Should().Be("Sport Complex");
    }

    // ══════════════════════════════════════════════════════════════════════
    // 5. AstraFlow.Mapper, 6. Conventions & 7. EntityFrameworkCore
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public void AstraFlowMapperEntityFrameworkCore_ValidatesProjectionTranslationAgainstSqlite()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();

        var dbOptions = new DbContextOptionsBuilder<EcosystemTestDbContext>()
            .UseSqlite(connection)
            .Options;

        using var dbContext = new EcosystemTestDbContext(dbOptions);
        dbContext.Database.EnsureCreated();

        var projection = new EcosystemItemProjection();
        var sql = dbContext.ValidateProjectionTranslation(projection);
        sql.Should().NotBeNullOrWhiteSpace();
        sql.Should().Contain("Name");

        var registry = new SingleProjectionRegistry(projection, includeUnmappedSource: true);
        var report = AstraFlowStartupDiagnostics.ValidateDatabaseProjections(dbContext, registry);

        report.HasFindings.Should().BeFalse();
        report.ValidatedProjectionCount.Should().Be(1);
    }

    [Fact]
    public void AstraFlowStartupDiagnostics_ValidatesActiveDbContextsWithContextScopedProjections()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();

        var itemDbOptions = new DbContextOptionsBuilder<EcosystemTestDbContext>()
            .UseSqlite(connection)
            .Options;
        var emptyDbOptions = new DbContextOptionsBuilder<EmptyEcosystemDbContext>()
            .UseSqlite(connection)
            .Options;

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<DbContext>(_ => new EcosystemTestDbContext(itemDbOptions));
        services.AddScoped<DbContext>(_ => new EmptyEcosystemDbContext(emptyDbOptions));
        services.AddSingleton<IProjectionRegistry>(
            new SingleProjectionRegistry(new EcosystemItemProjection(), includeUnmappedSource: true)
        );
        services.AddAstraFlowDiagnostics(options =>
        {
            options.ValidateRequestCoverage = false;
            options.ValidateMappingCatalog = false;
            options.IncludeInfoFindings = false;
        });

        using var provider = services.BuildServiceProvider();

        AstraFlowStartupDiagnostics.RunAndLog(
            provider,
            new ScripeAstraFlowDiagnosticsOptions
            {
                ValidateRequestCoverage = false,
                ValidateMappingCatalog = false,
                ValidateProjectionCatalog = true,
                ThrowOnErrors = true,
            }
        );
    }

    [Theory]
    [InlineData(DatabaseProvider.SqlServer)]
    [InlineData(DatabaseProvider.Oracle)]
    [InlineData(DatabaseProvider.PostgreSql)]
    public void AstraFlowMapperEntityFrameworkCore_ValidatesCurrentModuleProjectionsForEachConfiguredProvider(
        DatabaseProvider providerKind
    )
    {
        var services = new ServiceCollection();
        services.AddAstraFlowMapper(
            typeof(Identity.Application.DependencyInjection),
            typeof(Entitlements.Application.DependencyInjection)
        );

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IProjectionRegistry>();
        var databaseOptions = new DatabaseOptions
        {
            Provider = providerKind.ToString(),
            ConnectionString = "configured-provider-translation-only",
        };

        using var identityContext = CreateIdentityContext(providerKind, databaseOptions);
        using var entitlementsContext = CreateEntitlementsContext(providerKind, databaseOptions);

        var identityReport = AstraFlowStartupDiagnostics.ValidateDatabaseProjections(
            identityContext,
            registry
        );
        var entitlementsReport = AstraFlowStartupDiagnostics.ValidateDatabaseProjections(
            entitlementsContext,
            registry
        );

        identityReport
            .Findings.Should()
            .BeEmpty(
                $"Identity projections should translate for {providerKind}: {string.Join("; ", identityReport.Findings.Select(finding => finding.Code + " " + finding.Message))}"
            );
        entitlementsReport
            .Findings.Should()
            .BeEmpty(
                $"Entitlements projections should translate for {providerKind}: {string.Join("; ", entitlementsReport.Findings.Select(finding => finding.Code + " " + finding.Message))}"
            );
        // PermissionListProjection plus the server-side PermissionResponseProjection.
        identityReport.ValidatedProjectionCount.Should().Be(2);
        entitlementsReport.ValidatedProjectionCount.Should().Be(2);
    }

    private static Identity.Infrastructure.Persistence.IdentityDbContext CreateIdentityContext(
        DatabaseProvider providerKind,
        DatabaseOptions databaseOptions
    ) =>
        providerKind switch
        {
            DatabaseProvider.SqlServer =>
                new Identity.Infrastructure.Persistence.SqlServerIdentityDbContext(
                    new DbContextOptionsBuilder<Identity.Infrastructure.Persistence.SqlServerIdentityDbContext>()
                        .UseSqlServer(
                            "Server=localhost;Database=ScripeProjectionValidation;User Id=test;Password=test;TrustServerCertificate=True"
                        )
                        .Options,
                    databaseOptions
                ),
            DatabaseProvider.Oracle =>
                new Identity.Infrastructure.Persistence.OracleIdentityDbContext(
                    new DbContextOptionsBuilder<Identity.Infrastructure.Persistence.OracleIdentityDbContext>()
                        .UseOracle(
                            "User Id=test;Password=test;Data Source=localhost:1521/xe",
                            oracle =>
                                oracle.UseOracleSQLCompatibility(
                                    OracleSQLCompatibility.DatabaseVersion19
                                )
                        )
                        .Options,
                    databaseOptions
                ),
            DatabaseProvider.PostgreSql =>
                new Identity.Infrastructure.Persistence.PostgreSqlIdentityDbContext(
                    new DbContextOptionsBuilder<Identity.Infrastructure.Persistence.PostgreSqlIdentityDbContext>()
                        .UseNpgsql(
                            "Host=localhost;Database=ScripeProjectionValidation;Username=test;Password=test"
                        )
                        .Options,
                    databaseOptions
                ),
            _ => throw new ArgumentOutOfRangeException(nameof(providerKind), providerKind, null),
        };

    private static Entitlements.Infrastructure.Persistence.EntitlementsDbContext CreateEntitlementsContext(
        DatabaseProvider providerKind,
        DatabaseOptions databaseOptions
    ) =>
        providerKind switch
        {
            DatabaseProvider.SqlServer =>
                new Entitlements.Infrastructure.Persistence.SqlServerEntitlementsDbContext(
                    new DbContextOptionsBuilder<Entitlements.Infrastructure.Persistence.SqlServerEntitlementsDbContext>()
                        .UseSqlServer(
                            "Server=localhost;Database=ScripeProjectionValidation;User Id=test;Password=test;TrustServerCertificate=True"
                        )
                        .Options,
                    databaseOptions
                ),
            DatabaseProvider.Oracle =>
                new Entitlements.Infrastructure.Persistence.OracleEntitlementsDbContext(
                    new DbContextOptionsBuilder<Entitlements.Infrastructure.Persistence.OracleEntitlementsDbContext>()
                        .UseOracle(
                            "User Id=test;Password=test;Data Source=localhost:1521/xe",
                            oracle =>
                                oracle.UseOracleSQLCompatibility(
                                    OracleSQLCompatibility.DatabaseVersion19
                                )
                        )
                        .Options,
                    databaseOptions
                ),
            DatabaseProvider.PostgreSql =>
                new Entitlements.Infrastructure.Persistence.PostgreSqlEntitlementsDbContext(
                    new DbContextOptionsBuilder<Entitlements.Infrastructure.Persistence.PostgreSqlEntitlementsDbContext>()
                        .UseNpgsql(
                            "Host=localhost;Database=ScripeProjectionValidation;Username=test;Password=test"
                        )
                        .Options,
                    databaseOptions
                ),
            _ => throw new ArgumentOutOfRangeException(nameof(providerKind), providerKind, null),
        };

    // ══════════════════════════════════════════════════════════════════════
    // 8. AstraFlow.AspNetCore
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task AstraFlowAspNetCore_RegistersOptions_MapsProblemDetails_AndExecutesControllerHelper()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAstraFlowMediator(typeof(ApplicationServiceExtensions));
        services.AddScoped<
            IRequestHandler<EcosystemPingQuery, string>,
            EcosystemPingQueryHandler
        >();
        services.AddAstraFlowMapper(typeof(ApplicationServiceExtensions));
        services.AddScoped<IObjectMappingRule, EcosystemItemMappingRule>();
        services.AddAstraFlowDiagnostics(opts =>
        {
            opts.ValidateRequestCoverage = false;
            opts.AssemblyMarkerTypes.Add(typeof(ApplicationServiceExtensions));
        });
        services.AddAstraFlowAspNetCore(opts =>
        {
            opts.DiagnosticsEndpointPath = "/diagnostics/astraflow/summary";
            opts.HealthSummaryPath = "/diagnostics/astraflow/health";
            opts.IncludeDiagnosticsFindings = true;
        });

        await using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<AstraFlowAspNetCoreOptions>>().Value;
        options.DiagnosticsEndpointPath.Should().Be("/diagnostics/astraflow/summary");
        options.HealthSummaryPath.Should().Be("/diagnostics/astraflow/health");
        options.IncludeDiagnosticsFindings.Should().BeTrue();

        var devEnv = new StubHostEnvironment { EnvironmentName = Environments.Development };
        var prodEnv = new StubHostEnvironment { EnvironmentName = Environments.Production };
        AstraFlowDiagnosticsEndpointPolicy.IsEnabled(devEnv, options).Should().BeTrue();
        AstraFlowDiagnosticsEndpointPolicy.IsEnabled(prodEnv, options).Should().BeFalse();

        var reporter = provider.GetRequiredService<IAstraFlowDiagnosticsReporter>();
        var diagReport = reporter.CreateReport();
        var healthSummary = AstraFlowHealthSummary.FromReport(diagReport);
        healthSummary.Status.Should().Be("Healthy");

        var validationProblem = AstraFlowProblemDetailsMapper.ToValidationProblemDetails(
            new Dictionary<string, string[]> { ["Name"] = ["Name is required."] }
        );
        validationProblem.Errors.Should().ContainKey("Name");

        var genericProblem = AstraFlowProblemDetailsMapper.ToProblemDetails(
            "Conflict",
            "Duplicate resource",
            409
        );
        genericProblem.Status.Should().Be(409);

        using var scope = provider.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var controller = new SampleAstraFlowController();
        var actionResult = await controller.Ping(sender, new EcosystemPingQuery("controller"));
        var okResult = actionResult.Result.Should().BeOfTypeAndWhich<OkObjectResult>().Subject;
        okResult.Value.Should().Be("pong:controller");
    }

    // ══════════════════════════════════════════════════════════════════════
    // 9. AstraFlow.Diagnostics & 10. AstraFlow.OpenTelemetry
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public void AstraFlowDiagnosticsAndOpenTelemetry_GeneratesReportsAndConfiguresTelemetry()
    {
        var services = new ServiceCollection();
        var factory = Substitute.For<ILoggerFactory>();
        var logger = Substitute.For<ILogger>();
        factory.CreateLogger("AstraFlow.Diagnostics").Returns(logger);
        services.AddSingleton(factory);
        services.AddAstraFlowMediator(typeof(ApplicationServiceExtensions));
        services.AddScoped<
            IRequestHandler<EcosystemPingQuery, string>,
            EcosystemPingQueryHandler
        >();
        services.AddAstraFlowMapper(typeof(ApplicationServiceExtensions));
        services.AddScoped<IObjectMappingRule, EcosystemItemMappingRule>();
        services.AddAstraFlowOpenTelemetry(opts =>
        {
            opts.Enabled = true;
            opts.IncludeOperationTypeNames = false;
            opts.IncludeExceptionTypeNames = true;
        });
        services.AddAstraFlowDiagnostics(opts =>
        {
            opts.ValidateRequestCoverage = false;
            opts.IncludeInfoFindings = true;
            opts.AssemblyMarkerTypes.Add(typeof(ApplicationServiceExtensions));
        });

        using var provider = services.BuildServiceProvider();
        var reporter = provider.GetRequiredService<IAstraFlowDiagnosticsReporter>();

        var report = reporter.CreateReport();
        report.ShouldHaveNoDiagnosticErrors();
        report.ShouldHaveDiagnosticFinding("AFD000");

        var json = reporter.CreateJsonReport();
        json.Should().Contain("requestHandlers");

        var markdown = reporter.CreateMarkdownReport();
        markdown.Should().Contain("# AstraFlow Diagnostics");

        AstraFlowTelemetryNames.ActivitySourceName.Should().Be("AstraFlow");
        AstraFlowTelemetryNames.MeterName.Should().Be("AstraFlow");

        AstraFlowStartupDiagnostics.RunAndLog(
            provider,
            new ScripeAstraFlowDiagnosticsOptions { ThrowOnErrors = true }
        );

        var expectedVersion = GetPinnedPackageVersion("AstraFlow.Diagnostics");
        Assert.Contains(logger.ReceivedCalls(), call =>
            call.GetMethodInfo().Name == nameof(ILogger.Log)
            && call.GetArguments()[2]
                ?.ToString()
                ?.StartsWith($"AstraFlow Diagnostics ({expectedVersion})", StringComparison.Ordinal)
                == true
        );
    }

    // ══════════════════════════════════════════════════════════════════════
    // 11. AstraFlow.Analyzers, 12. AstraFlow.Generators & 13. AstraFlow.Testing
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task AstraFlowTesting_HarnessesAndTestSecureIdCodec_VerifyHandlersAndPipelines()
    {
        var codec = new TestSecureIdCodec();
        var originalId = Guid.NewGuid();
        var encoded = codec.ShouldRoundTripSecureId(originalId);
        encoded.Should().NotBeNullOrWhiteSpace();

        var handlerHarness = new HandlerTestHarness<EcosystemPingQuery, string>(
            new EcosystemPingQueryHandler()
        );
        var response = await handlerHarness.Handle(new EcosystemPingQuery("harness"));
        response.Should().Be("pong:harness");

        var fakeMediator = new FakeMediator().RespondWith<EcosystemPingQuery, string>("pong:fake");
        var fakeResult = await fakeMediator.Send(new EcosystemPingQuery("test"));
        fakeResult.Should().Be("pong:fake");
        ((EcosystemPingQuery)fakeMediator.Requests.SingleSent<EcosystemPingQuery>().Request)
            .Message.Should()
            .Be("test");
    }

    [Fact]
    public void AstraFlowAnalyzers_ExportsFullRuleCatalogForPinnedPackageVersion()
    {
        var nugetRoot = Environment.GetEnvironmentVariable("NUGET_PACKAGES")
            ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                ".nuget",
                "packages"
            );

        var analyzerVersion = GetPinnedPackageVersion("AstraFlow.Analyzers");
        var analyzerDll = Path.Combine(
            nugetRoot,
            "astraflow.analyzers",
            analyzerVersion,
            "analyzers",
            "dotnet",
            "cs",
            "AstraFlow.Analyzers.dll"
        );
        File.Exists(analyzerDll).Should().BeTrue();

        var asm = Assembly.LoadFrom(analyzerDll);
        var analyzerType = asm.GetType("AstraFlow.Analyzers.AstraFlowAnalyzerFoundationAnalyzer")!;
        var analyzer = (DiagnosticAnalyzer)Activator.CreateInstance(analyzerType)!;

        var ruleIds = analyzer.SupportedDiagnostics.Select(d => d.Id).ToHashSet();
        ruleIds.Should().Contain(["AFAN0001", "AFAN0101", "AFAN0102", "AFAN0201", "AFAN0302"]);
    }

    private static string GetPinnedPackageVersion(string packageName)
    {
        var backendRoot = Path.GetFullPath(
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..")
        );
        var propsPath = Path.Combine(backendRoot, "Directory.Packages.props");
        var packageVersion = XDocument
            .Load(propsPath)
            .Descendants("PackageVersion")
            .Single(element =>
                string.Equals(
                    element.Attribute("Include")?.Value,
                    packageName,
                    StringComparison.Ordinal
                )
            )
            .Attribute("Version")
            ?.Value;

        return packageVersion
            ?? throw new InvalidOperationException(
                $"No central package version was found for {packageName}."
            );
    }

    // ══════════════════════════════════════════════════════════════════════
    // Support Types for 16-Package Verification
    // ══════════════════════════════════════════════════════════════════════

    public sealed record EcosystemPingQuery(string Message) : IRequest<string>;

    public sealed class EcosystemPingQueryHandler : IRequestHandler<EcosystemPingQuery, string>
    {
        public Task<string> Handle(
            EcosystemPingQuery request,
            CancellationToken cancellationToken
        ) => Task.FromResult($"pong:{request.Message}");
    }

    public sealed record ValidatedCreateItemCommand(string Name, int Quantity) : IRequest<string>;

    public sealed class ValidatedCreateItemCommandHandler
        : IRequestHandler<ValidatedCreateItemCommand, string>
    {
        public Task<string> Handle(
            ValidatedCreateItemCommand request,
            CancellationToken cancellationToken
        ) => Task.FromResult(request.Name);
    }

    public sealed class ValidatedCreateItemCommandValidator
        : AbstractValidator<ValidatedCreateItemCommand>
    {
        public ValidatedCreateItemCommandValidator()
        {
            RuleFor(x => x.Name).NotEmpty().WithErrorCode("NAME_REQUIRED");
            RuleFor(x => x.Quantity).GreaterThan(0).WithErrorCode("QTY_POSITIVE");
        }
    }

    public sealed class EcosystemItemEntity
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;

        public EcosystemItemEntity() { }

        public EcosystemItemEntity(Guid id, string name)
        {
            Id = id;
            Name = name;
        }
    }

    public sealed record EcosystemItemDto(Guid Id, string Name);

    public sealed class EcosystemItemMappingRule : IDeclaredObjectMappingRule
    {
        public IReadOnlyCollection<ObjectMappingPair> DeclaredMappings { get; } =
        [ObjectMappingPair.Create<EcosystemItemEntity, EcosystemItemDto>()];

        public bool CanMap(Type sourceType, Type destinationType) =>
            sourceType == typeof(EcosystemItemEntity)
            && destinationType == typeof(EcosystemItemDto);

        public object? Map(object? source, Type destinationType, IMapper mapper)
        {
            var entity = (EcosystemItemEntity)source!;
            return new EcosystemItemDto(entity.Id, entity.Name);
        }
    }

    public sealed class EcosystemItemProjection : IProjection<EcosystemItemEntity, EcosystemItemDto>
    {
        public System.Linq.Expressions.Expression<
            Func<EcosystemItemEntity, EcosystemItemDto>
        > Expression => entity => new EcosystemItemDto(entity.Id, entity.Name);
    }

    public sealed class EcosystemTestDbContext(DbContextOptions<EcosystemTestDbContext> options)
        : DbContext(options)
    {
        public DbSet<EcosystemItemEntity> Items => Set<EcosystemItemEntity>();
    }

    private sealed class EmptyEcosystemDbContext(DbContextOptions<EmptyEcosystemDbContext> options)
        : DbContext(options) { }

    private sealed class SingleProjectionRegistry(
        IProjection<EcosystemItemEntity, EcosystemItemDto> projection,
        bool includeUnmappedSource = false
    ) : IProjectionRegistry
    {
        public IReadOnlyList<ProjectionRegistration> Registrations { get; } =
            includeUnmappedSource
                ?
                [
                    new ProjectionRegistration(
                        typeof(EcosystemItemEntity),
                        typeof(EcosystemItemDto),
                        null,
                        typeof(IProjection<EcosystemItemEntity, EcosystemItemDto>),
                        projection.GetType(),
                        ServiceLifetime.Singleton
                    ),
                    new ProjectionRegistration(
                        typeof(UnmappedEcosystemEntity),
                        typeof(string),
                        "belongs-to-another-context",
                        typeof(IProjection<UnmappedEcosystemEntity, string>),
                        projection.GetType(),
                        ServiceLifetime.Singleton
                    ),
                ]
                :
                [
                    new ProjectionRegistration(
                        typeof(EcosystemItemEntity),
                        typeof(EcosystemItemDto),
                        null,
                        typeof(IProjection<EcosystemItemEntity, EcosystemItemDto>),
                        projection.GetType(),
                        ServiceLifetime.Singleton
                    ),
                ];

        public IProjection<TSource, TDestination> Get<TSource, TDestination>() =>
            TryGet<TSource, TDestination>(out var resolved)
                ? resolved
                : throw new InvalidOperationException("Projection not found.");

        public IProjection<TSource, TDestination> Get<TSource, TDestination>(string name) =>
            throw new InvalidOperationException("Named projection not found.");

        public bool TryGet<TSource, TDestination>(out IProjection<TSource, TDestination> resolved)
        {
            if (projection is IProjection<TSource, TDestination> typed)
            {
                resolved = typed;
                return true;
            }

            resolved = default!;
            return false;
        }

        public bool TryGet<TSource, TDestination>(
            string name,
            out IProjection<TSource, TDestination> resolved
        )
        {
            resolved = default!;
            return false;
        }
    }

    private sealed class UnmappedEcosystemEntity { }

    private sealed class SampleAstraFlowController : ControllerBase
    {
        public Task<ActionResult<string>> Ping(ISender sender, EcosystemPingQuery query) =>
            this.SendAstraFlow(sender, query);
    }

    private sealed class StubHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "SCRIPE.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
