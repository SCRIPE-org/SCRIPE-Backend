using System.Text.RegularExpressions;
using FluentAssertions;

namespace Identity.Application.Tests;

public class ArchitectureGuardTests
{
    [Fact]
    public void IdentityApplication_ShouldNotUse_TaskRun_ForWorkflowExecution()
    {
        var files = GetIdentityApplicationCsFiles();
        var violations = new List<string>();

        foreach (var file in files)
        {
            var content = File.ReadAllText(file);
            if (content.Contains("Task.Run(", StringComparison.Ordinal))
            {
                violations.Add(Path.GetRelativePath(GetRepoRoot(), file));
            }
        }

        violations.Should().BeEmpty("Task.Run in application handlers hides failures and breaks request-lifecycle guarantees.");
    }

    [Fact]
    public void IdentityApplication_ShouldNotUse_UnobservedFireAndForgetAsyncCalls()
    {
        var files = GetIdentityApplicationCsFiles();
        var violations = new List<string>();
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

        violations.Should().BeEmpty("unobserved async calls can swallow exceptions and create non-deterministic behavior.");
    }

    [Fact]
    public void IdentityApplication_ShouldNotUse_BareCatchBlocks()
    {
        var files = GetIdentityApplicationCsFiles();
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

        violations.Should().BeEmpty("bare catch blocks hide root causes and make diagnostics difficult.");
    }

    [Fact]
    public void IdentityApplication_ShouldNotUse_CancellationTokenNone()
    {
        var files = GetIdentityApplicationCsFiles();
        var violations = files
            .Where(file =>
                File.ReadAllText(file).Contains("CancellationToken.None", StringComparison.Ordinal)
            )
            .Select(file => Path.GetRelativePath(GetRepoRoot(), file))
            .ToList();

        violations.Should().BeEmpty(
            "handlers should propagate provided cancellation tokens instead of CancellationToken.None."
        );
    }

    private static IEnumerable<string> GetIdentityApplicationCsFiles()
    {
        var root = GetRepoRoot();
        var target = Path.Combine(root, "src", "Modules", "Identity", "Identity.Application");

        return Directory.EnumerateFiles(target, "*.cs", SearchOption.AllDirectories)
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
