using System.Reflection;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using global::Identity.Application.DTOs.Account;
using global::Identity.Application.Services;
using NSubstitute;
using TestCommon.Authorization;

namespace API.UnitTests.Security;

/// <summary>
/// Completeness guard ensuring every permission registered by every <see cref="IModulePermissionProvider"/>
/// resolves to a concrete module feature gate or <c>IdentityCore</c> in <see cref="AccountFeatureGateEvaluator"/>
/// (never falling through to the unmapped fail-closed branch), while unknown/unmapped scopes strictly fail closed.
/// </summary>
public sealed class AccountFeatureGateCompletenessTests
{
    [Theory]
    [InlineData("customer-accounts.view", true)]
    [InlineData("customer-accounts.assign_group", true)]
    [InlineData("users.view", true)]
    [InlineData("users-extra.view", false)]
    [InlineData(RetiredIdentityContract.ViewPermission, false)]
    [InlineData("customer-accounts-extra.view", false)]
    public void ScopeWithoutModuleKey_RequiresTheExactActiveResource(string scope, bool active)
    {
        var result = AccountFeatureGateEvaluator.ResolveScopeGate(scope, moduleKey: null);
        Assert.Equal(
            active
                ? AccountFeatureGateEvaluator.ScopeGateKind.IdentityCore
                : AccountFeatureGateEvaluator.ScopeGateKind.Unmapped,
            result.Kind
        );
    }

    private static IReadOnlyList<IModulePermissionProvider> LoadAllPermissionProviders()
    {
        var apiAssembly = typeof(API.Extensions.MiddlewarePipeline).Assembly;
        var candidateAssemblies = new HashSet<Assembly> { apiAssembly };

        foreach (var referenced in apiAssembly.GetReferencedAssemblies())
        {
            if (
                referenced.Name is not null
                && referenced.Name.EndsWith(".Infrastructure", StringComparison.Ordinal)
            )
            {
                candidateAssemblies.Add(Assembly.Load(referenced));
            }
        }

        return candidateAssemblies
            .SelectMany(a => a.GetTypes())
            .Where(t =>
                typeof(IModulePermissionProvider).IsAssignableFrom(t) && t.IsClass && !t.IsAbstract
            )
            .Distinct()
            .Select(t => (IModulePermissionProvider)Activator.CreateInstance(t)!)
            .ToList();
    }

    [Fact]
    public async Task AllRegisteredModulePermissions_MustResolveToFeatureGateOrIdentityCore_AndUnmappedMustFailClosed()
    {
        var providers = LoadAllPermissionProviders();
        providers.Count.Should().BeGreaterThanOrEqualTo(19);

        var unmappedWithModuleKey = new List<string>();
        var unmappedWithoutModuleKey = new List<string>();
        var scopeCatalog = new List<AccountPatScopeOptionDto>();
        var effectivePermissions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var provider in providers)
        {
            foreach (var def in provider.GetPermissions())
            {
                var code = $"{def.Resource}.{def.Action}";
                var moduleKey = !string.IsNullOrWhiteSpace(def.RequiredModule)
                    ? def.RequiredModule!
                    : (
                        !string.IsNullOrWhiteSpace(def.Category)
                            ? def.Category!
                            : provider.ModuleName
                    );

                var withKey = AccountFeatureGateEvaluator.ResolveScopeGate(code, moduleKey);
                if (withKey.Kind == AccountFeatureGateEvaluator.ScopeGateKind.Unmapped)
                {
                    unmappedWithModuleKey.Add(
                        $"{provider.ModuleName}:{code} (moduleKey={moduleKey})"
                    );
                }

                var prefixOnly = AccountFeatureGateEvaluator.ResolveScopeGate(
                    code,
                    moduleKey: null
                );
                if (prefixOnly.Kind == AccountFeatureGateEvaluator.ScopeGateKind.Unmapped)
                {
                    unmappedWithoutModuleKey.Add($"{provider.ModuleName}:{code}");
                }

                if (effectivePermissions.Add(code))
                {
                    scopeCatalog.Add(
                        new AccountPatScopeOptionDto(code, code, moduleKey, null, false)
                    );
                }
            }
        }

        Assert.True(
            unmappedWithModuleKey.Count == 0,
            $"Unmapped with moduleKey: {string.Join(", ", unmappedWithModuleKey)}"
        );
        Assert.True(
            unmappedWithoutModuleKey.Count == 0,
            $"Unmapped without moduleKey: {string.Join(", ", unmappedWithoutModuleKey)}"
        );

        // Add synthetic unmapped scope to prove fail-closed rejection even when all real flags are enabled
        const string unknownCode = "futuremodule.secret.execute";
        effectivePermissions.Add(unknownCode);
        scopeCatalog.Add(
            new AccountPatScopeOptionDto(
                unknownCode,
                unknownCode,
                "UnregisteredModule",
                null,
                false
            )
        );

        var tenantId = Guid.NewGuid();
        var allEnabledChecker = Substitute.For<IFeatureChecker>();
        allEnabledChecker
            .IsEnabledAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var capability = new AccountScopePolicyHelper.CallerCapabilityContext(
            IsPlatformUser: false,
            EffectivePermissions: effectivePermissions,
            PlatformOnlyCodes: new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            ScopeCatalog: scopeCatalog
        );

        var filtered = await AccountFeatureGateEvaluator.FilterCapabilitiesByFeaturesAsync(
            capability,
            tenantId,
            allEnabledChecker,
            CancellationToken.None
        );

        filtered.EffectivePermissions.Should().NotContain(unknownCode);
        filtered.ScopeCatalog.Should().NotContain(s => s.Code == unknownCode);
        filtered.EffectivePermissions.Count.Should().Be(effectivePermissions.Count - 1);
        filtered.ScopeCatalog.Count.Should().Be(scopeCatalog.Count - 1);
    }
}
