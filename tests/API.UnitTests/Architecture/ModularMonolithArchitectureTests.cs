using System.Reflection;
using System.Xml.Linq;
using API.Extensions;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Infrastructure.BackgroundJobs;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace API.UnitTests.Architecture;

/// <summary>
/// Automated Modular Monolith boundary, layer purity, DI completeness, and CQRS dispatch
/// invariants enforced across <c>Core</c>, <c>Modules/*</c>, and <c>Host/API</c>.
/// </summary>
public sealed class ModularMonolithArchitectureTests
{
    private static readonly string BackendRoot = ResolveBackendRoot();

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

    /// <summary>
    /// Module <c>*.Application</c> assemblies that still consume <c>Microsoft.AspNetCore.*</c>
    /// abstractions transitively through <c>Core.Application</c> (SAML HTTP request/action types
    /// and guest session HTTP context helpers) outside the <c>SCRIPE-840</c> module-boundary
    /// remediation scope. All six remediated assemblies (<c>CatalogPricing</c>,
    /// <c>CustomFields</c>, <c>Entitlements</c>, <c>Finance</c>, <c>CRM</c>, <c>DataTransfer</c>)
    /// have zero exemptions.
    /// </summary>
    private static readonly IReadOnlySet<string> TrackedTransitiveAspNetApplicationAssemblies =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Identity.Application",
            "Venue.Application",
        };

    [Fact]
    public void ModuleProjects_MustHaveZeroCrossModuleProjectReferences()
    {
        var moduleCsprojs = GetModuleProjectFiles();
        var modulesRoot =
            Path.GetFullPath(Path.Combine(BackendRoot, "src", "Modules"))
            + Path.DirectorySeparatorChar;
        var violations = new List<string>();

        foreach (var csproj in moduleCsprojs)
        {
            var owningModule = GetOwningModuleName(csproj);
            var projDir = Path.GetDirectoryName(csproj)!;
            var referencedProjects = GetProjectReferences(csproj);

            foreach (var refPath in referencedProjects)
            {
                var normalizedRel = NormalizeRelativePath(refPath);
                var resolvedTarget = Path.GetFullPath(Path.Combine(projDir, normalizedRel));
                if (resolvedTarget.StartsWith(modulesRoot, StringComparison.OrdinalIgnoreCase))
                {
                    var refModule = resolvedTarget
                        .Substring(modulesRoot.Length)
                        .Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)[0];
                    if (!string.Equals(owningModule, refModule, StringComparison.OrdinalIgnoreCase))
                    {
                        violations.Add(
                            $"{Path.GetFileName(csproj)} (module {owningModule}) references cross-module project '{refPath}' (module {refModule})"
                        );
                    }
                }
            }
        }

        violations
            .Should()
            .BeEmpty(
                "sovereign modules must collaborate via Core contracts/events/projection IDs rather than direct project references. Violations: "
                    + string.Join("; ", violations)
            );
    }

    [Fact]
    public void SolutionProjects_MustHaveZeroCircularProjectReferences()
    {
        var allCsprojs = Directory
            .EnumerateFiles(
                Path.Combine(BackendRoot, "src"),
                "*.csproj",
                SearchOption.AllDirectories
            )
            .Select(Path.GetFullPath)
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var graph = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var unresolved = new List<string>();
        var totalEdges = 0;
        foreach (var proj in allCsprojs)
        {
            var dir = Path.GetDirectoryName(proj)!;
            var edges = new List<string>();
            foreach (var rel in GetProjectReferences(proj))
            {
                var resolved = Path.GetFullPath(Path.Combine(dir, NormalizeRelativePath(rel)));
                if (!File.Exists(resolved))
                {
                    unresolved.Add($"{Path.GetFileName(proj)} -> {rel} ({resolved})");
                    continue;
                }
                edges.Add(resolved);
                totalEdges++;
            }
            graph[proj] = edges;
        }

        unresolved
            .Should()
            .BeEmpty("every ProjectReference in src/*.csproj must resolve on all OS platforms");
        totalEdges
            .Should()
            .BeGreaterThan(
                0,
                "solution dependency graph must contain resolved ProjectReference edges"
            );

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
                            .SkipWhile(x =>
                                !string.Equals(x, next, StringComparison.OrdinalIgnoreCase)
                            )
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
            .EnumerateFiles(
                Path.Combine(BackendRoot, "src"),
                "*.Domain.csproj",
                SearchOption.AllDirectories
            )
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            .ToList();

        domainCsprojs.Should().NotBeEmpty();
        var violations = new List<string>();

        foreach (var csproj in domainCsprojs)
        {
            foreach (var pkg in GetPackageReferences(csproj))
            {
                if (
                    pkg.StartsWith(
                        "Microsoft.EntityFrameworkCore",
                        StringComparison.OrdinalIgnoreCase
                    ) || pkg.StartsWith("Microsoft.AspNetCore", StringComparison.OrdinalIgnoreCase)
                )
                {
                    violations.Add(
                        $"{Path.GetFileName(csproj)} has forbidden package reference '{pkg}'"
                    );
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
                    violations.Add(
                        $"{Path.GetFileName(csproj)} references outer layer '{projRef}'"
                    );
                }
            }
        }

        violations
            .Should()
            .BeEmpty(
                "Domain projects must stay free of EF Core, ASP.NET Core, Application, and Infrastructure dependencies. Violations: "
                    + string.Join("; ", violations)
            );
    }

    [Fact]
    public void ApplicationProjects_MustNotReferenceInfrastructureOrUnexpectedEfCore()
    {
        var appCsprojs = Directory
            .EnumerateFiles(
                Path.Combine(BackendRoot, "src"),
                "*.Application.csproj",
                SearchOption.AllDirectories
            )
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            .ToList();

        appCsprojs.Should().NotBeEmpty();
        var violations = new List<string>();
        var modulesRoot = Path.Combine(BackendRoot, "src", "Modules") + Path.DirectorySeparatorChar;

        foreach (var csproj in appCsprojs)
        {
            var projectName = Path.GetFileNameWithoutExtension(csproj);
            var isModuleProject = csproj.StartsWith(
                modulesRoot,
                StringComparison.OrdinalIgnoreCase
            );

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
                        pkg.Equals(
                            "Microsoft.EntityFrameworkCore",
                            StringComparison.OrdinalIgnoreCase
                        )
                        || pkg.StartsWith(
                            "Microsoft.EntityFrameworkCore.",
                            StringComparison.OrdinalIgnoreCase
                        )
                    )
                )
                {
                    violations.Add(
                        $"{projectName} has forbidden EF Core PackageReference '{pkg}' (move EF Core usage to *.Infrastructure)"
                    );
                }

                if (pkg.StartsWith("Microsoft.AspNetCore", StringComparison.OrdinalIgnoreCase))
                {
                    violations.Add($"{projectName} references ASP.NET Core package '{pkg}'");
                }
            }

            foreach (var fw in GetFrameworkReferences(csproj))
            {
                if (
                    fw.StartsWith("Microsoft.AspNetCore", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(
                        projectName,
                        "Core.Application",
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    violations.Add(
                        $"{projectName} declares unauthorized ASP.NET Core FrameworkReference '{fw}'"
                    );
                }
            }
        }

        violations
            .Should()
            .BeEmpty(
                "Application layer must not depend on Infrastructure, ASP.NET Core, or EF Core packages. Violations: "
                    + string.Join("; ", violations)
            );
    }

    [Fact]
    public void ApplicationAssemblies_MustNotReferenceEfCoreOrUnexpectedAspNetCore()
    {
        var moduleAppCsprojNames = Directory
            .EnumerateFiles(
                Path.Combine(BackendRoot, "src", "Modules"),
                "*.Application.csproj",
                SearchOption.AllDirectories
            )
            .Select(Path.GetFileNameWithoutExtension)
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToList();

        moduleAppCsprojNames.Should().NotBeEmpty();

        var appAssemblies = LoadApplicationAssemblies()
            .ToDictionary(a => a.GetName().Name!, a => a, StringComparer.OrdinalIgnoreCase);

        var violations = new List<string>();
        foreach (var moduleAppName in moduleAppCsprojNames)
        {
            if (!appAssemblies.TryGetValue(moduleAppName!, out var assembly))
            {
                violations.Add($"{moduleAppName} assembly was not found in test output directory");
                continue;
            }

            var referencedNames = assembly
                .GetReferencedAssemblies()
                .Select(a => a.Name!)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .ToList();

            foreach (
                var efRef in referencedNames.Where(n =>
                    n.Equals("Microsoft.EntityFrameworkCore", StringComparison.OrdinalIgnoreCase)
                    || n.StartsWith(
                        "Microsoft.EntityFrameworkCore.",
                        StringComparison.OrdinalIgnoreCase
                    )
                )
            )
            {
                violations.Add($"{moduleAppName} references EF Core assembly '{efRef}'");
            }

            if (!TrackedTransitiveAspNetApplicationAssemblies.Contains(moduleAppName!))
            {
                foreach (
                    var aspRef in referencedNames.Where(n =>
                        n.Equals("Microsoft.AspNetCore", StringComparison.OrdinalIgnoreCase)
                        || n.StartsWith("Microsoft.AspNetCore.", StringComparison.OrdinalIgnoreCase)
                    )
                )
                {
                    violations.Add($"{moduleAppName} references ASP.NET Core assembly '{aspRef}'");
                }
            }
        }

        violations
            .Should()
            .BeEmpty(
                "compiled module *.Application assemblies must not reference EF Core or unapproved ASP.NET Core assemblies. Violations: "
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

                var isHandler = type.GetInterfaces()
                    .Any(i =>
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

                foreach (
                    var ctor in type.GetConstructors(
                        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
                    )
                )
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

        violations
            .Should()
            .BeEmpty(
                "CQRS handlers must declare explicit constructor or keyed dependencies instead of resolving services via IServiceProvider. Violations: "
                    + string.Join("; ", violations)
            );
    }

    [Fact]
    public void AutoRegisteredJobs_MustAllBeRegisteredInDiContainer()
    {
        var apiAssembly = typeof(DynamicModuleName).Assembly;
        var assembliesToScan = new HashSet<Assembly>
        {
            apiAssembly,
            typeof(IAutoRegisteredJob).Assembly,
        };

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

        jobTypes
            .Should()
            .NotBeEmpty("at least Core and module IAutoRegisteredJob workers must exist");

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
        var interfaceDescriptors = services
            .Where(d => d.ServiceType == typeof(IAutoRegisteredJob))
            .ToList();

        foreach (var descriptor in interfaceDescriptors)
        {
            if (descriptor.ImplementationType is not null)
            {
                registeredAutoJobTargets.Add(descriptor.ImplementationType);
            }
            else if (descriptor.ImplementationInstance is not null)
            {
                registeredAutoJobTargets.Add(descriptor.ImplementationInstance.GetType());
            }
            else if (descriptor.ImplementationFactory is not null)
            {
                // AddAutoJob<T>() or AddScoped<IAutoRegisteredJob>(sp => sp.GetRequiredService<T>())
                // embeds T in either the factory method's declaring generic type or its method body/closure.
                var factoryMethod = descriptor.ImplementationFactory.Method;
                if (factoryMethod.IsGenericMethod)
                {
                    foreach (var ga in factoryMethod.GetGenericArguments())
                    {
                        if (typeof(IAutoRegisteredJob).IsAssignableFrom(ga))
                            registeredAutoJobTargets.Add(ga);
                    }
                }
                var declType = factoryMethod.DeclaringType;
                if (declType is not null && declType.IsGenericType)
                {
                    foreach (var ga in declType.GetGenericArguments())
                    {
                        if (typeof(IAutoRegisteredJob).IsAssignableFrom(ga))
                            registeredAutoJobTargets.Add(ga);
                    }
                }
            }
        }

        // Also match source-level IAutoRegisteredJob factory registrations for non-generic lambdas
        // (`AddScoped<IAutoRegisteredJob>(sp => sp.GetRequiredService<ConcreteJob>())`) so concrete-only
        // registrations without an IAutoRegisteredJob interface binding always fail.
        var diSources = Directory
            .EnumerateFiles(
                Path.Combine(BackendRoot, "src"),
                "DependencyInjection*.cs",
                SearchOption.AllDirectories
            )
            .Select(File.ReadAllText)
            .ToList();
        var combinedDiSource = string.Join("\n", diSources);
        var registeredConcreteJobServices = services
            .Where(d => typeof(IAutoRegisteredJob).IsAssignableFrom(d.ServiceType))
            .Select(d => d.ServiceType)
            .ToHashSet();

        var missing = new List<string>();
        foreach (var t in jobTypes)
        {
            if (registeredAutoJobTargets.Contains(t))
                continue;

            var hasInterfaceFactorySource =
                registeredConcreteJobServices.Contains(t)
                && (
                    combinedDiSource.Contains($"AddAutoJob<{t.Name}>", StringComparison.Ordinal)
                    || combinedDiSource.Contains(
                        $"GetRequiredService<{t.Name}>",
                        StringComparison.Ordinal
                    )
                );
            if (!hasInterfaceFactorySource)
            {
                missing.Add(t.FullName!);
            }
        }

        interfaceDescriptors
            .Count.Should()
            .BeGreaterThanOrEqualTo(
                jobTypes.Count,
                "DI container must register an IAutoRegisteredJob service descriptor for every concrete job type"
            );

        missing
            .Should()
            .BeEmpty(
                "every concrete IAutoRegisteredJob implementation must be registered as IAutoRegisteredJob in DI so scheduled runners resolve it. Missing: "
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

        violations
            .Should()
            .BeEmpty(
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

        throw new DirectoryNotFoundException(
            "Could not locate SCRIPE-Backend root containing SCRIPE.sln"
        );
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

    private static string NormalizeRelativePath(string path) =>
        path.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);

    private static IEnumerable<string> GetPackageReferences(string csprojPath)
    {
        var doc = XDocument.Load(csprojPath);
        return doc.Descendants()
            .Where(e => e.Name.LocalName == "PackageReference")
            .Select(e => e.Attribute("Include")?.Value)
            .Where(v => !string.IsNullOrWhiteSpace(v))!;
    }

    private static IEnumerable<string> GetFrameworkReferences(string csprojPath)
    {
        var doc = XDocument.Load(csprojPath);
        return doc.Descendants()
            .Where(e => e.Name.LocalName == "FrameworkReference")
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
