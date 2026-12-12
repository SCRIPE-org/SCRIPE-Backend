using System.Reflection;
using System.Xml.Linq;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Infrastructure.BackgroundJobs;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using API.Extensions;

namespace API.UnitTests.Architecture;

/// <summary>
/// Automated Modular Monolith boundary, layer purity, DI completeness, and CQRS dispatch
/// invariants enforced across <c>Core</c>, <c>Modules/*</c>, and <c>Host/API</c>.
/// </summary>
public sealed class ModularMonolithArchitectureTests
{
    private static readonly string BackendRoot = ResolveBackendRoot();

    /// <summary>
    /// Explicitly tracked <c>*.Application.csproj</c> modules that still reference
    /// <c>Microsoft.EntityFrameworkCore</c> solely for <c>DbUpdateException</c> idempotency-replay
    /// detection or bounded exception handling pending a dedicated abstraction. New modules MUST
    /// NOT add Entity Framework Core to their Application layer.
    /// </summary>
    private static readonly IReadOnlySet<string> TrackedApplicationEfCoreExceptions =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "CatalogPricing.Application",
            "CustomFields.Application",
            "Entitlements.Application",
            "Finance.Application",
        };

    /// <summary>
    /// Explicitly documented infrastructure/streaming API controllers that do not dispatch via
    /// AstraFlow <see cref="ISender"/>. All business controllers MUST dispatch through <see cref="ISender"/>.
    /// </summary>
    private static readonly IReadOnlySet<string> DocumentedNonMediatorControllers =
        new HashSet<string>(StringComparer.Ordinal)
        {
            "API.Controllers.UploadsController",
            "API.Controllers.SystemDiagnosticsController",
        };

    [Fact]
    public void ModuleProjects_MustHaveZeroCrossModuleProjectReferences()
    {
        var moduleCsprojs = GetModuleProjectFiles();
        var violations = new List<string>();

        foreach (var csproj in moduleCsprojs)
        {
            var owningModule = GetOwningModuleName(csproj);
            var referencedProjects = GetProjectReferences(csproj);

            foreach (var refPath in referencedProjects)
            {
                var normalized = refPath.Replace('/', '\\');
                if (normalized.Contains("\\Modules\\", StringComparison.OrdinalIgnoreCase))
                {
                    var refModule = ExtractModuleNameFromReference(normalized);
                    if (!string.Equals(owningModule, refModule, StringComparison.OrdinalIgnoreCase))
                    {
                        violations.Add(
                            $"{Path.GetFileName(csproj)} (module {owningModule}) references cross-module project '{refPath}' (module {refModule})"
                        );
                    }
                }
            }
        }

        violations.Should().BeEmpty(
            "sovereign modules must collaborate via Core contracts/events/projection IDs rather than direct project references. Violations: "
                + string.Join("; ", violations)
        );
    }

    [Fact]
    public void SolutionProjects_MustHaveZeroCircularProjectReferences()
    {
        var allCsprojs = Directory
            .EnumerateFiles(Path.Combine(BackendRoot, "src"), "*.csproj", SearchOption.AllDirectories)
            .Select(Path.GetFullPath)
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var graph = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var proj in allCsprojs)
        {
            var dir = Path.GetDirectoryName(proj)!;
            var edges = GetProjectReferences(proj)
                .Select(rel => Path.GetFullPath(Path.Combine(dir, rel)))
                .Where(File.Exists)
                .ToList();
            graph[proj] = edges;
        }

        var state = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase); // 0=unvisited, 1=visiting, 2=done
        var cycles = new List<string>();
        var stack = new Stack<string>();

        void Dfs(string node)
        {
            state[node] = 1;
            stack.Push(node);

            if (graph.TryGetValue(node, out var neighbors))
            {
                foreach (var next in neighbors)
                {
                    var nextState = state.GetValueOrDefault(next);
                    if (nextState == 1)
                    {
                        var cycle = stack
                            .Reverse()
                            .SkipWhile(x => !string.Equals(x, next, StringComparison.OrdinalIgnoreCase))
                            .Append(next)
                            .Select(Path.GetFileNameWithoutExtension);
                        cycles.Add(string.Join(" -> ", cycle));
                    }
                    else if (nextState == 0)
                    {
                        Dfs(next);
                    }
                }
            }

            stack.Pop();
            state[node] = 2;
        }

        foreach (var node in allCsprojs)
        {
            if (state.GetValueOrDefault(node) == 0)
            {
                Dfs(node);
            }
        }

        cycles.Should().BeEmpty("project dependency graph must remain strictly acyclic");
    }

    [Fact]
    public void DomainProjects_MustNotDependOnEfCoreAspNetCoreOrOuterLayers()
    {
        var domainCsprojs = Directory
            .EnumerateFiles(Path.Combine(BackendRoot, "src"), "*.Domain.csproj", SearchOption.AllDirectories)
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            .ToList();

        domainCsprojs.Should().NotBeEmpty();
        var violations = new List<string>();

        foreach (var csproj in domainCsprojs)
        {
            foreach (var pkg in GetPackageReferences(csproj))
            {
                if (
                    pkg.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.OrdinalIgnoreCase)
                    || pkg.StartsWith("Microsoft.AspNetCore", StringComparison.OrdinalIgnoreCase)
                )
                {
                    violations.Add($"{Path.GetFileName(csproj)} has forbidden package reference '{pkg}'");
                }
            }

            foreach (var projRef in GetProjectReferences(csproj))
            {
                var file = Path.GetFileNameWithoutExtension(projRef);
                if (
                    file.EndsWith(".Application", StringComparison.OrdinalIgnoreCase)
                    || file.EndsWith(".Infrastructure", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(file, "API", StringComparison.OrdinalIgnoreCase)
                )
                {
                    violations.Add($"{Path.GetFileName(csproj)} references outer layer '{projRef}'");
                }
            }
        }

        violations.Should().BeEmpty(
            "Domain projects must stay free of EF Core, ASP.NET Core, Application, and Infrastructure dependencies. Violations: "
                + string.Join("; ", violations)
        );
    }

    [Fact]
    public void ApplicationProjects_MustNotReferenceInfrastructureOrUnexpectedEfCore()
    {
        var appCsprojs = Directory
            .EnumerateFiles(Path.Combine(BackendRoot, "src"), "*.Application.csproj", SearchOption.AllDirectories)
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            .ToList();

        appCsprojs.Should().NotBeEmpty();
        var violations = new List<string>();
        var modulesRoot = Path.Combine(BackendRoot, "src", "Modules") + Path.DirectorySeparatorChar;

        foreach (var csproj in appCsprojs)
        {
            var projectName = Path.GetFileNameWithoutExtension(csproj);
            var isModuleProject = csproj.StartsWith(modulesRoot, StringComparison.OrdinalIgnoreCase);

            foreach (var projRef in GetProjectReferences(csproj))
            {
                var file = Path.GetFileNameWithoutExtension(projRef);
                if (
                    file.EndsWith(".Infrastructure", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(file, "API", StringComparison.OrdinalIgnoreCase)
                )
                {
                    violations.Add($"{projectName} references outer layer '{projRef}'");
                }
            }

            foreach (var pkg in GetPackageReferences(csproj))
            {
                if (
                    isModuleProject
                    && (
                        pkg.Equals("Microsoft.EntityFrameworkCore", StringComparison.OrdinalIgnoreCase)
                        || pkg.StartsWith("Microsoft.EntityFrameworkCore.", StringComparison.OrdinalIgnoreCase)
                    )
                )
                {
                    if (!TrackedApplicationEfCoreExceptions.Contains(projectName))
                    {
                        violations.Add(
                            $"{projectName} has unauthorized EF Core PackageReference '{pkg}' (only tracked DbUpdateException exceptions allowed)"
                        );
                    }
                }

                if (pkg.StartsWith("Microsoft.AspNetCore", StringComparison.OrdinalIgnoreCase))
                {
                    violations.Add($"{projectName} references ASP.NET Core package '{pkg}'");
                }
            }
        }

        violations.Should().BeEmpty(
            "Application layer must not depend on Infrastructure, ASP.NET Core, or unapproved EF Core packages. Violations: "
                + string.Join("; ", violations)
        );
    }

    [Fact]
    public void ApplicationRequestHandlers_MustNotInjectIServiceProvider()
    {
        var appAssemblies = LoadApplicationAssemblies();
        appAssemblies.Should().NotBeEmpty();

        var violations = new List<string>();

        foreach (var assembly in appAssemblies)
        {
            foreach (var type in GetLoadableTypes(assembly))
            {
                if (type.IsAbstract || type.IsInterface)
                {
                    continue;
                }

                var isHandler = type.GetInterfaces().Any(i =>
                    i.IsGenericType
                    && (
                        i.GetGenericTypeDefinition() == typeof(IRequestHandler<,>)
                        || i.GetGenericTypeDefinition() == typeof(IRequestHandler<>)
                    )
                );

                if (!isHandler)
                {
                    continue;
                }

                foreach (var ctor in type.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                {
                    if (ctor.GetParameters().Any(p => p.ParameterType == typeof(IServiceProvider)))
                    {
                        violations.Add(
                            $"{assembly.GetName().Name}: handler {type.FullName} injects IServiceProvider (anti-pattern service locator)"
                        );
                    }
                }
            }
        }

        violations.Should().BeEmpty(
            "CQRS handlers must declare explicit constructor or keyed dependencies instead of resolving services via IServiceProvider. Violations: "
                + string.Join("; ", violations)
        );
    }

    [Fact]
    public void AutoRegisteredJobs_MustAllBeRegisteredInDiContainer()
    {
        var apiAssembly = typeof(DynamicModuleName).Assembly;
        var assembliesToScan = new HashSet<Assembly> { apiAssembly, typeof(IAutoRegisteredJob).Assembly };

        var baseDir = Path.GetDirectoryName(apiAssembly.Location)!;
        foreach (var dll in Directory.EnumerateFiles(baseDir, "*.Infrastructure.dll"))
        {
            assembliesToScan.Add(Assembly.LoadFrom(dll));
        }

        var jobTypes = assembliesToScan
            .SelectMany(GetLoadableTypes)
            .Where(t =>
                t.IsClass
                && !t.IsAbstract
                && !t.IsGenericTypeDefinition
                && typeof(IAutoRegisteredJob).IsAssignableFrom(t)
            )
            .Distinct()
            .OrderBy(t => t.FullName, StringComparer.Ordinal)
            .ToList();

        jobTypes.Should().NotBeEmpty("at least Core and module IAutoRegisteredJob workers must exist");

        // Build full monolith builder (MODULE_NAME = empty/unset) and verify every concrete
        // IAutoRegisteredJob type is registered in DI so scheduled runners resolve it.
        var prevModuleName = Environment.GetEnvironmentVariable("MODULE_NAME");
        IServiceCollection services;
        try
        {
            Environment.SetEnvironmentVariable("MODULE_NAME", "");
            var builder = WebApplication.CreateBuilder(
                new WebApplicationOptions { EnvironmentName = "Development", Args = [] }
            );
            builder.Configuration.Sources.Clear();
            builder.Configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Database:Mode"] = "Single",
                    ["Database:Provider"] = "PostgreSql",
                    ["Database:ConnectionString"] =
                        "Host=localhost;Port=5432;Database=SCRIPE_TEST;Username=postgres;Password=postgres;",
                    ["Jwt:Secret"] = "ArchTestJwtSecretKeyAtLeast32CharsLong123456!",
                    ["IdEncryption:Key"] = "ArchTestIdEncryptionKeyAtLeast32Chars12345!",
                    ["Security:InternalApiKey"] = "ArchTestInternalApiKeyAtLeast32CharsLong123456!",
                    ["Email:Provider"] = "Dev",
                    ["Email:Mode"] = "Dev",
                    ["BackgroundJobs:Enabled"] = "true",
                    ["Cache:Mode"] = "Memory",
                    ["EventBus:Provider"] = "InProcess",
                }
            );
            builder.RegisterCoreServices();
            builder.RegisterModules();
            builder.RegisterAdditionalServices();
            services = builder.Services;
        }
        finally
        {
            Environment.SetEnvironmentVariable("MODULE_NAME", prevModuleName);
        }

        var registeredAutoJobTargets = new HashSet<Type>();
        var registeredConcreteJobServices = new HashSet<Type>();

        foreach (var descriptor in services)
        {
            if (descriptor.ServiceType == typeof(IAutoRegisteredJob) && descriptor.ImplementationType is not null)
            {
                registeredAutoJobTargets.Add(descriptor.ImplementationType);
            }
            if (typeof(IAutoRegisteredJob).IsAssignableFrom(descriptor.ServiceType))
            {
                registeredConcreteJobServices.Add(descriptor.ServiceType);
                if (descriptor.ImplementationType is not null)
                {
                    registeredConcreteJobServices.Add(descriptor.ImplementationType);
                }
            }
        }

        // Factory registrations (services.AddScoped<IAutoRegisteredJob>(sp => sp.GetRequiredService<ConcreteJob>()))
        // require ConcreteJob itself to be in the ServiceCollection as a ServiceType.
        var missing = jobTypes
            .Where(t => !registeredAutoJobTargets.Contains(t) && !registeredConcreteJobServices.Contains(t))
            .Select(t => t.FullName!)
            .ToList();

        missing.Should().BeEmpty(
            "every concrete IAutoRegisteredJob implementation must be registered in DI so scheduled runners resolve it. Missing: "
                + string.Join("; ", missing)
        );
    }

    [Fact]
    public void ApiControllers_MustDispatchViaISender()
    {
        var apiAssembly = typeof(DynamicModuleName).Assembly;
        var controllerTypes = GetLoadableTypes(apiAssembly)
            .Where(t => t.IsClass && !t.IsAbstract && typeof(ControllerBase).IsAssignableFrom(t))
            .OrderBy(t => t.FullName, StringComparer.Ordinal)
            .ToList();

        controllerTypes.Should().NotBeEmpty();

        var violations = new List<string>();
        foreach (var controller in controllerTypes)
        {
            var fullName = controller.FullName ?? controller.Name;
            if (DocumentedNonMediatorControllers.Contains(fullName))
            {
                continue;
            }

            var hasSender = controller
                .GetConstructors(BindingFlags.Public | BindingFlags.Instance)
                .Any(c => c.GetParameters().Any(p => p.ParameterType == typeof(ISender)));

            if (!hasSender)
            {
                violations.Add($"{fullName} does not inject AstraFlow.Mediator.ISender");
            }
        }

        violations.Should().BeEmpty(
            "API controllers must stay thin CQRS adapters dispatching through AstraFlow.Mediator.ISender. Violations: "
                + string.Join("; ", violations)
        );
    }

    private static string ResolveBackendRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (
                Directory.Exists(Path.Combine(dir.FullName, "src"))
                && File.Exists(Path.Combine(dir.FullName, "SCRIPE-Backend.slnx"))
            )
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate SCRIPE-Backend root containing SCRIPE.sln");
    }

    private static List<string> GetModuleProjectFiles()
    {
        var modulesRoot = Path.Combine(BackendRoot, "src", "Modules");
        return Directory
            .EnumerateFiles(modulesRoot, "*.csproj", SearchOption.AllDirectories)
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string GetOwningModuleName(string csprojPath)
    {
        var modulesRoot = Path.Combine(BackendRoot, "src", "Modules") + Path.DirectorySeparatorChar;
        var relative = csprojPath.Substring(modulesRoot.Length);
        return relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)[0];
    }

    private static string ExtractModuleNameFromReference(string normalizedRef)
    {
        const string marker = "\\Modules\\";
        var idx = normalizedRef.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (idx < 0)
        {
            return string.Empty;
        }
        var rest = normalizedRef.Substring(idx + marker.Length);
        return rest.Split('\\', '/')[0];
    }

    private static IEnumerable<string> GetProjectReferences(string csprojPath)
    {
        var doc = XDocument.Load(csprojPath);
        return doc.Descendants()
            .Where(e => e.Name.LocalName == "ProjectReference")
            .Select(e => e.Attribute("Include")?.Value)
            .Where(v => !string.IsNullOrWhiteSpace(v))!;
    }

    private static IEnumerable<string> GetPackageReferences(string csprojPath)
    {
        var doc = XDocument.Load(csprojPath);
        return doc.Descendants()
            .Where(e => e.Name.LocalName == "PackageReference")
            .Select(e => e.Attribute("Include")?.Value)
            .Where(v => !string.IsNullOrWhiteSpace(v))!;
    }

    private static List<Assembly> LoadApplicationAssemblies()
    {
        var baseDir = Path.GetDirectoryName(typeof(DynamicModuleName).Assembly.Location)!;
        var result = new List<Assembly>();
        foreach (var dll in Directory.EnumerateFiles(baseDir, "*.Application.dll"))
        {
            if (Path.GetFileName(dll).StartsWith("Microsoft.", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            result.Add(Assembly.LoadFrom(dll));
        }
        return result;
    }

    private static IEnumerable<Type> GetLoadableTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            return ex.Types.Where(t => t is not null)!;
        }
    }
}
