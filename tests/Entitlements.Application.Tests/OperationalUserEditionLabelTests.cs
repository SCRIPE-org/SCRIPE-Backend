using System.Text.RegularExpressions;
using AstraFlow.Assertions;

namespace Entitlements.Application.Tests;

/// <summary>
/// Ensures <c>Identity.Users.MaxPerTenant</c> display labels seeded by <c>EditionSeeder</c>
/// reflect operational user terminology in both English and Arabic rather than legacy admin copy.
/// </summary>
public sealed partial class OperationalUserEditionLabelTests
{
    [Fact]
    public void EditionSeeder_IdentityUsersMaxPerTenantLabels_UseOperationalUserCopy()
    {
        var path = RepoSourceLocator.Find(
            "src",
            "Modules",
            "Entitlements",
            "Entitlements.Infrastructure",
            "Persistence",
            "Seeding",
            "EditionSeeder.cs"
        );

        var source = File.ReadAllText(path);
        var matches = MaxUsersLabelAssignmentRegex().Matches(source);

        matches.Count.Should().Be(5);
        foreach (Match match in matches)
        {
            var en = match.Groups["en"].Value;
            var ar = match.Groups["ar"].Value;

            en.Should().Contain("User");
            en.Should().NotContain("Admin");
            ar.Should().Contain("مستخدم");
            ar.Should().NotContain("مسؤول");
        }
    }

    [GeneratedRegex(
        """\["Identity\.Users\.MaxPerTenant"\]\s*=\s*\(\s*"(?<en>[^"]+)"\s*,\s*"(?<ar>[^"]+)"\s*\)"""
    )]
    private static partial Regex MaxUsersLabelAssignmentRegex();
}
