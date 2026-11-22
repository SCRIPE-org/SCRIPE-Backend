using API.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;

namespace CustomFields.Application.Tests.Composition;

/// <summary>
/// Covers the CustomFields/Media cross-module composition guard in
/// <c>API.Extensions.ModuleRegistration.RegisterModules</c> (src/Host/API/Extensions/ModuleRegistration.cs).
///
/// WHY THIS GUARD NEEDS A TEST AT ALL. CustomFields' FileValueTypeHandler and ImageValueTypeHandler
/// take Media's <c>IMediaFileOwnershipReader</c> as a REQUIRED constructor parameter, and that port's
/// only registration in the solution is <c>AddMediaModule</c>. CustomFields.Application registers both
/// handlers unconditionally, and ValueTypeHandlerRegistry is constructed from
/// <c>IEnumerable&lt;IValueTypeHandler&gt;</c> — so a deployment that loads CustomFields without Media
/// cannot build the registry at all, and EVERY custom-field read and write fails, not just the two
/// media value types. Nothing under src/Host/API configures ValidateOnBuild/ValidateScopes, so that
/// failure does not surface at startup: the process boots clean and 500s on the first custom-field
/// request. The guard converts that into a loud startup failure, and this class is what keeps the guard
/// honest.
///
/// NOTE ON PLACEMENT. These tests live here rather than next to the other three composition guards'
/// subject matter in tests/API.IntegrationTests/Runtime/RuntimeArchitectureTests.cs for two reasons.
/// First, `scripe test` appends `--filter FullyQualifiedName!~API.IntegrationTests` whenever no Docker
/// daemon is detected, so a guard test placed in that assembly would be silently skipped by the normal
/// verification pass — the one place it most needs to run. Second, RuntimeArchitectureTests mutates the
/// process-wide MODULE_NAME environment variable and is currently the only class in its assembly that
/// does; keeping this class in a different assembly (therefore a different test host process) means the
/// two cannot race over that variable.
///
/// The three older guards — Identity/CustomFields, ResourceSchedulingBooking/PartyKernel and
/// FacilityOperations/OrganizationCore — still have no equivalent coverage.
/// </summary>
public sealed class ModuleCompositionGuardTests
{
    /// <summary>
    /// A server-role name that appears in no appsettings file, so this test's own in-memory
    /// configuration is the only source that defines it. That keeps the test hermetic: appsettings.json
    /// is gitignored and absent from a fresh checkout, so anchoring on a real role name would make the
    /// result depend on whether an untracked file happens to exist.
    /// </summary>
    private const string RoleName = "CustomFieldsWithoutMedia";

    /// <summary>
    /// The failure mode this guard exists for: a role that composes CustomFields (plus Identity, so the
    /// older Identity/CustomFields guard is satisfied and cannot be what throws) but omits Media.
    ///
    /// The guard runs before any AddXModule call, so nothing here needs a database, a connection string
    /// or Docker — the throw happens while the guard inputs are still being evaluated.
    /// </summary>
    [Fact]
    public void RegisterModules_ThrowsNamingMedia_WhenRoleComposesCustomFieldsWithoutMedia()
    {
        using var moduleName = new EnvironmentVariableScope("MODULE_NAME", RoleName);
        var builder = WebApplication.CreateBuilder();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                [$"Architecture:ServerRoles:{RoleName}:Services:0"] = "CustomFields",
                [$"Architecture:ServerRoles:{RoleName}:Services:1"] = "Identity",
            }
        );

        var act = () => builder.RegisterModules();

        var message = act.Should()
            .Throw<InvalidOperationException>(
                "a role that loads CustomFields without Media must fail at startup, not on the first "
                    + "custom-field request"
            )
            .Which.Message;

        // The message has to be actionable by whoever hits it at 3am, so assert on the parts that make
        // it so rather than only on the fact that something threw: the missing module, the two handlers
        // that force the dependency, the port itself, and the exact config key that fixes it.
        message.Should().Contain("Media");
        message.Should().Contain("FileValueTypeHandler");
        message.Should().Contain("ImageValueTypeHandler");
        message.Should().Contain("IMediaFileOwnershipReader");
        message.Should().Contain($"Architecture:ServerRoles:{RoleName}:Services");
    }

    /// <summary>
    /// The other half of the fix: the guard must be unreachable for the roles the host composes by
    /// itself. Every MODULE_NAME whose fallback pulls in CustomFields must pull in Media too, otherwise
    /// the guard above would turn a supported default deployment into a startup crash instead of
    /// letting it work.
    ///
    /// Asserted through <see cref="DynamicModuleName"/> on an EMPTY configuration, which is what
    /// selects the fallback branch (a role present under Architecture:ServerRoles takes its service
    /// list from config instead). This is the precise thing the fix changed; the test above covers what
    /// happens when Media is genuinely absent.
    /// </summary>
    [Theory]
    [InlineData("CustomFields")]
    [InlineData("Identity")]
    [InlineData("Auth")]
    public void DynamicModuleNameFallback_ActivatesMedia_ForEveryRoleThatActivatesCustomFields(
        string role
    )
    {
        var emptyConfiguration = new ConfigurationBuilder().Build();

        var moduleName = new DynamicModuleName(role, emptyConfiguration);

        moduleName
            .Equals("CustomFields", StringComparison.OrdinalIgnoreCase)
            .Should()
            .BeTrue(
                $"the {role} role's fallback is expected to activate CustomFields -- if this ever stops "
                    + "being true, this test is guarding the wrong role list"
            );
        moduleName
            .Equals("Media", StringComparison.OrdinalIgnoreCase)
            .Should()
            .BeTrue(
                $"the {role} role activates CustomFields, whose File/Image handlers require Media's "
                    + "IMediaFileOwnershipReader, so the same fallback must activate Media"
            );
    }

    /// <summary>
    /// Restores MODULE_NAME on dispose so a failed assertion cannot leak the variable into the rest of
    /// the run. A local copy: RuntimeArchitectureTests has the same helper, but as a private nested
    /// type in another assembly.
    /// </summary>
    private sealed class EnvironmentVariableScope : IDisposable
    {
        private readonly string _name;
        private readonly string? _previousValue;

        public EnvironmentVariableScope(string name, string? value)
        {
            _name = name;
            _previousValue = Environment.GetEnvironmentVariable(name);
            Environment.SetEnvironmentVariable(name, value);
        }

        public void Dispose() => Environment.SetEnvironmentVariable(_name, _previousValue);
    }
}
