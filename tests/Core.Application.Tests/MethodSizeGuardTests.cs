using FluentAssertions;

namespace Core.Application.Tests;

public class MethodSizeGuardTests
{
    private const int DefaultMaxHandleMethodLines = 140;

    // Existing large handlers are allowlisted with a bounded ceiling.
    // This prevents silent growth while allowing incremental decomposition.
    private static readonly Dictionary<string, int> AllowlistedHandleMaxLines = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        ["src/Modules/Identity/Identity.Application/Commands/OAuthApplication/UpdateOAuthApplicationCommandHandler.cs"] = 220,
        ["src/Modules/Identity/Identity.Application/Commands/OAuthApplication/CreateOAuthApplicationCommandHandler.cs"] = 210,
        ["src/Modules/Identity/Identity.Application/Commands/Tenant/DeleteTenantCommandHandler.cs"] = 170,
        ["src/Modules/Identity/Identity.Application/Commands/Tenant/CreateTenantCommandHandler.cs"] = 380,
        ["src/Modules/Identity/Identity.Application/Commands/Tenant/UpdateTenantPermissionsCommandHandler.cs"] = 240,
        ["src/Modules/Identity/Identity.Application/Commands/Admin/AssignRoleToAdminCommandHandler.cs"] = 200,
        ["src/Modules/Identity/Identity.Application/Commands/Admin/TransferAdminCommandHandler.cs"] = 240,
        ["src/Modules/Identity/Identity.Application/Commands/Admin/SyncAdminRolesCommandHandler.cs"] = 230,
        ["src/Modules/Identity/Identity.Application/Commands/Admin/CreateAdminCommandHandler.cs"] = 320,
        ["src/Modules/Identity/Identity.Application/Commands/Auth/RefreshTokenCommandHandler.cs"] = 170,
        ["src/Modules/Identity/Identity.Application/Commands/Auth/Verify2FACommandHandler.cs"] = 190,
        ["src/Modules/Identity/Identity.Application/Commands/Auth/AdminLoginCommandHandler.cs"] = 270,
        ["src/Modules/Identity/Identity.Application/Queries/Dashboard/ExportDashboardAnalyticsQueryHandler.cs"] = 180,
        ["src/Modules/Identity/Identity.Application/Queries/Dashboard/ExportDashboardSecurityQueryHandler.cs"] = 190,
        ["src/Modules/Identity/Identity.Application/Queries/Audit/ExportAuditLogsQueryHandler.cs"] = 220,
        ["src/Modules/Entitlements/Entitlements.Application/Commands/CreateEditionCommandHandler.cs"] = 200,
        ["src/Modules/Entitlements/Entitlements.Application/Commands/Billing/CreateCheckoutSessionCommandHandler.cs"] = 230,
        ["src/Modules/Entitlements/Entitlements.Application/Commands/Subscriptions/CancelSubscriptionCommandHandler.cs"] = 280,
        ["src/Modules/Entitlements/Entitlements.Application/Commands/Subscriptions/ChangeEditionCommandHandler.cs"] = 430,
        ["src/Modules/Entitlements/Entitlements.Application/Commands/Subscriptions/AssignEditionCommandHandler.cs"] = 400,
        ["src/Modules/Entitlements/Entitlements.Application/Commands/Subscriptions/SuspendSubscriptionCommandHandler.cs"] = 260,
        ["src/Modules/Entitlements/Entitlements.Application/Queries/SubscriptionExportQueryHandler.cs"] = 310,
    };

    [Fact]
    public void HandlerHandleMethods_ShouldStayWithinBoundedLineThresholds()
    {
        var root = GetRepoRoot();
        var handlerFiles = GetHandlerFiles(root);
        var violations = new List<string>();

        foreach (var file in handlerFiles)
        {
            var relative = Path.GetRelativePath(root, file).Replace('\\', '/');
            var lines = File.ReadAllLines(file);

            var handleRanges = FindHandleMethodRanges(lines);
            foreach (var (startLine, endLine) in handleRanges)
            {
                var lineCount = endLine - startLine + 1;
                var maxAllowed = AllowlistedHandleMaxLines.TryGetValue(relative, out var allowlistedMax)
                    ? allowlistedMax
                    : DefaultMaxHandleMethodLines;

                if (lineCount > maxAllowed)
                {
                    violations.Add(
                        $"{relative} Handle() lines={lineCount}, allowed={maxAllowed} (start line {startLine})"
                    );
                }
            }
        }

        violations.Should().BeEmpty(
            "large Handle methods are a maintainability hotspot and should remain bounded."
        );
    }

    private static IEnumerable<(int startLine, int endLine)> FindHandleMethodRanges(string[] lines)
    {
        var ranges = new List<(int startLine, int endLine)>();
        for (var i = 0; i < lines.Length; i++)
        {
            if (!lines[i].Contains("Handle(", StringComparison.Ordinal))
                continue;
            if (!lines[i].Contains("public", StringComparison.Ordinal))
                continue;

            // Find first opening brace after method signature start
            var start = i;
            var braceFound = false;
            var depth = 0;
            var end = i;

            for (var j = i; j < lines.Length; j++)
            {
                foreach (var ch in lines[j])
                {
                    if (ch == '{')
                    {
                        depth++;
                        braceFound = true;
                    }
                    else if (ch == '}')
                    {
                        depth--;
                    }
                }

                if (braceFound && depth == 0)
                {
                    end = j;
                    break;
                }
            }

            if (braceFound && end >= start)
            {
                ranges.Add((start + 1, end + 1));
                i = end;
            }
        }

        return ranges;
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
