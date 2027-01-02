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

    [Theory]
    [InlineData("hrms-projects.view")]
    [InlineData("hrms-projects.manage-all-sites")]
    [InlineData("daily-wages.view")]
    [InlineData("daily-wages.muster")]
    [InlineData("project-cost-allocations.view")]
    [InlineData("project-cost-allocations.approve")]
    [InlineData("employee-advances.view")]
    [InlineData("employee-advances.approve")]
    [InlineData("employee-penalties.view")]
    [InlineData("employee-penalties.approve")]
    [InlineData("employee-custody.view")]
    [InlineData("employee-custody.manage")]
    [InlineData("statutory-compliance.view")]
    [InlineData("statutory-compliance.export")]
    [InlineData("payroll-bank-files.view")]
    [InlineData("payroll-bank-files.export")]
    [InlineData("end-of-service.view")]
    [InlineData("end-of-service.approve")]
    public void HrmsContractingPermissions_ResolveToHrmsEnabled_WithAndWithoutModuleKey(string code)
    {
        var withModuleKey = AccountFeatureGateEvaluator.ResolveScopeGate(code, moduleKey: "Hrms");
        Assert.Equal(AccountFeatureGateEvaluator.ScopeGateKind.FeatureFlags, withModuleKey.Kind);
        Assert.Equal(["Hrms.Enabled"], withModuleKey.RequiredAnyFeatures);

        var withoutModuleKey = AccountFeatureGateEvaluator.ResolveScopeGate(code, moduleKey: null);
        Assert.Equal(AccountFeatureGateEvaluator.ScopeGateKind.FeatureFlags, withoutModuleKey.Kind);
        Assert.Equal(["Hrms.Enabled"], withoutModuleKey.RequiredAnyFeatures);
    }

    [Theory]
    [InlineData("daily-wages-extra.view")]
    [InlineData("employee-advances-extra.approve")]
    [InlineData("employee-custody-extra.manage")]
    [InlineData("employee-penalties-extra.approve")]
    [InlineData("end-of-service-unknown.view")]
    [InlineData("payroll-bank-files-v2.export")]
    [InlineData("project-cost-allocations-extra.view")]
    [InlineData("statutory-compliance-other.view")]
    [InlineData("unknown-hrms.view")]
    public void UnknownSiblingPrefixesWithoutModuleKey_FailClosedAsUnmapped(string code)
    {
        var result = AccountFeatureGateEvaluator.ResolveScopeGate(code, moduleKey: null);
        Assert.Equal(AccountFeatureGateEvaluator.ScopeGateKind.Unmapped, result.Kind);
    }

    [Fact]
    public async Task FilterCapabilitiesByFeaturesAsync_WhenHrmsDisabled_StripsContractingScopesWithAndWithoutModuleKey()
    {
        string[] hrmsCodes =
        [
            "hrms-projects.view",
            "daily-wages.approve",
            "project-cost-allocations.calculate",
            "employee-advances.create",
            "employee-penalties.view",
            "employee-custody.manage",
            "statutory-compliance.export",
            "payroll-bank-files.export",
            "end-of-service.approve",
        ];

        var effectivePermissions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "users.view",
        };
        var scopeCatalog = new List<AccountPatScopeOptionDto>
        {
            new("users.view", "users.view", "Identity", null, false),
        };

        for (var i = 0; i < hrmsCodes.Length; i++)
        {
            var code = hrmsCodes[i];
            effectivePermissions.Add(code);
            // Alternate explicit moduleKey vs null/empty to prove both paths enforce Hrms.Enabled.
            var moduleKey = i % 2 == 0 ? "Hrms" : "";
            scopeCatalog.Add(new AccountPatScopeOptionDto(code, code, moduleKey, null, false));
        }

        var tenantId = Guid.NewGuid();
        var checker = Substitute.For<IFeatureChecker>();
        checker
            .IsEnabledAsync(tenantId, "Hrms.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);

        var capability = new AccountScopePolicyHelper.CallerCapabilityContext(
            IsPlatformUser: false,
            EffectivePermissions: effectivePermissions,
            PlatformOnlyCodes: new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            ScopeCatalog: scopeCatalog
        );

        var filtered = await AccountFeatureGateEvaluator.FilterCapabilitiesByFeaturesAsync(
            capability,
            tenantId,
            checker,
            CancellationToken.None
        );

        filtered.EffectivePermissions.Should().Contain("users.view");
        filtered.ScopeCatalog.Should().Contain(s => s.Code == "users.view");
        foreach (var code in hrmsCodes)
        {
            filtered.EffectivePermissions.Should().NotContain(code);
            filtered.ScopeCatalog.Should().NotContain(s => s.Code == code);
        }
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
