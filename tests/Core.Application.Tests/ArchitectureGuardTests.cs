using System.Text.RegularExpressions;
using FluentAssertions;

namespace Core.Application.Tests;

public class ArchitectureGuardTests
{
    [Fact]
    public void CoreAndEntitlementsApplication_ShouldNotUse_TaskRun_ForUseCaseExecution()
    {
        var files = GetTargetFiles();
        var violations = files
            .Where(file => File.ReadAllText(file).Contains("Task.Run(", StringComparison.Ordinal))
            .Select(file => Path.GetRelativePath(GetRepoRoot(), file))
            .ToList();

        violations.Should().BeEmpty("Task.Run in application use-cases introduces hidden failures and lifecycle ambiguity.");
    }

    [Fact]
    public void CoreAndEntitlementsApplication_ShouldNotUse_FireAndForgetDiscardAsyncCalls()
    {
        var files = GetTargetFiles();
        var violations = new List<string>();

        // Match only true assignment-discard fire-and-forget patterns at line start.
        // Avoid false positives such as discard lambda parameters: `_ => await ...`.
        var fireAndForgetRegex = new Regex(
            @"^\s*_\s*=\s*[^;]*Async\(",
            RegexOptions.Compiled | RegexOptions.Multiline
        );

        foreach (var file in files)
        {
            var content = File.ReadAllText(file);
            if (fireAndForgetRegex.IsMatch(content))
            {
                violations.Add(Path.GetRelativePath(GetRepoRoot(), file));
            }
        }

        violations.Should().BeEmpty("discarded async calls can swallow exceptions and make flow non-deterministic.");
    }

    [Fact]
    public void CoreAndEntitlementsApplication_ShouldNotUse_BareCatchBlocks()
    {
        var files = GetTargetFiles();
        var violations = new List<string>();
        var bareCatchRegex = new Regex(
            @"^\s*catch\s*$|^\s*catch\s*\{\s*$",
            RegexOptions.Compiled | RegexOptions.Multiline
        );

        foreach (var file in files)
        {
            var content = File.ReadAllText(file);
            if (bareCatchRegex.IsMatch(content))
            {
                violations.Add(Path.GetRelativePath(GetRepoRoot(), file));
            }
        }

        violations.Should().BeEmpty("bare catch blocks hide root causes and degrade diagnostics.");
    }

    [Fact]
    public void CoreAndEntitlementsApplication_ShouldNotUse_CancellationTokenNone()
    {
        var files = GetTargetFiles();
        var violations = files
            .Where(file =>
                File.ReadAllText(file).Contains("CancellationToken.None", StringComparison.Ordinal)
            )
            .Select(file => Path.GetRelativePath(GetRepoRoot(), file))
            .ToList();

        violations.Should().BeEmpty(
            "application layer should flow request cancellation tokens explicitly."
        );
    }

    private static IEnumerable<string> GetTargetFiles()
    {
        var root = GetRepoRoot();
        var targets = new[]
        {
            Path.Combine(root, "src", "Core", "Core.Application"),
            Path.Combine(root, "src", "Modules", "Entitlements", "Entitlements.Application"),
        };

        return targets.SelectMany(target =>
                Directory.EnumerateFiles(target, "*.cs", SearchOption.AllDirectories)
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
