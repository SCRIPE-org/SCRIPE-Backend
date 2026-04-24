using System.Text.RegularExpressions;
using FluentAssertions;

namespace Core.Application.Tests;

public class ConstructorGuardTests
{
    // Soft architectural threshold for handler constructor dependency count.
    // Existing high-complexity handlers are allowlisted with explicit ceilings below.
    private const int DefaultMaxDependencies = 12;

    private static readonly Dictionary<string, int> AllowlistedMaxDependencies = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        ["src/Modules/Entitlements/Entitlements.Application/Commands/Billing/ProcessStripeWebhookCommandHandler.cs"] = 14,
        ["src/Modules/Entitlements/Entitlements.Application/Commands/Subscriptions/ChangeEditionCommandHandler.cs"] = 19,
        ["src/Modules/Entitlements/Entitlements.Application/Commands/Subscriptions/AssignEditionCommandHandler.cs"] = 19,
        ["src/Modules/Identity/Identity.Application/Commands/Admin/CreateAdminCommandHandler.cs"] = 14,
        ["src/Modules/Identity/Identity.Application/Commands/Auth/AdminLoginCommandHandler.cs"] = 12,
        ["src/Modules/Identity/Identity.Application/Commands/Tenant/UpdateTenantPermissionsCommandHandler.cs"] = 12,
        ["src/Modules/Identity/Identity.Application/Commands/Tenant/CreateTenantCommandHandler.cs"] = 17,
        ["src/Modules/Identity/Identity.Application/Commands/Tenant/DeleteTenantCommandHandler.cs"] = 13,
    };

    [Fact]
    public void ApplicationHandlers_ShouldStayWithinConstructorDependencyThresholds()
    {
        var root = GetRepoRoot();
        var handlerFiles = GetHandlerFiles(root);
        var violations = new List<string>();

        foreach (var file in handlerFiles)
        {
            var relative = Path.GetRelativePath(root, file).Replace('\\', '/');
            var content = File.ReadAllText(file);

            var className = TryGetPrimaryClassName(content);
            if (className == null)
                continue;

            var count = TryGetConstructorParameterCount(content, className);
            if (count == null)
                continue;

            var maxAllowed = AllowlistedMaxDependencies.TryGetValue(relative, out var allowlistedMax)
                ? allowlistedMax
                : DefaultMaxDependencies;

            if (count.Value > maxAllowed)
            {
                violations.Add(
                    $"{relative} has {count.Value} constructor dependencies (max allowed: {maxAllowed})"
                );
            }
        }

        violations.Should().BeEmpty(
            "constructor dependency count is a strong SRP/complexity signal and should remain constrained."
        );
    }

    private static IEnumerable<string> GetHandlerFiles(string root)
    {
        var targets = new[]
        {
            Path.Combine(root, "src", "Core", "Core.Application"),
            Path.Combine(root, "src", "Modules", "Identity", "Identity.Application"),
            Path.Combine(root, "src", "Modules", "Entitlements", "Entitlements.Application"),
        };

        return targets.SelectMany(dir =>
                Directory.EnumerateFiles(dir, "*Handler.cs", SearchOption.AllDirectories)
            )
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"));
    }

    private static string? TryGetPrimaryClassName(string content)
    {
        var match = Regex.Match(content, @"class\s+(?<name>\w+)");
        return match.Success ? match.Groups["name"].Value : null;
    }

    private static int? TryGetConstructorParameterCount(string content, string className)
    {
        var ctor = Regex.Match(
            content,
            $@"public\s+{Regex.Escape(className)}\s*\((?<params>[\s\S]*?)\)\s*\{{",
            RegexOptions.Singleline
        );

        if (!ctor.Success)
            return null;

        var parameters = ctor.Groups["params"].Value.Trim();
        if (string.IsNullOrWhiteSpace(parameters))
            return 0;

        var depth = 0;
        var count = 1;
        foreach (var ch in parameters)
        {
            if (ch is '<' or '(' or '[')
                depth++;
            else if (ch is '>' or ')' or ']')
                depth = Math.Max(0, depth - 1);
            else if (ch == ',' && depth == 0)
                count++;
        }

        return count;
    }

    private static string GetRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            var slnPath = Path.Combine(dir.FullName, "NEXORA-Backend.sln");
            if (File.Exists(slnPath))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate repository root (NEXORA-Backend.sln).");
    }
}
