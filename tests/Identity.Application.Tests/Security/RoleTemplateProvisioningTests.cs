using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Identity.Application.Commands.Role;
using Identity.Application.Queries.Role;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests.Security;

/// <summary>
/// Adversarial verification of production tenant-agnostic CRM role templates:
/// - Edition feature gating (<c>CRM.Enabled</c>) hides and blocks CRM templates for unentitled tenants.
/// - Tenant permission pool intersection excludes unentitled and <c>PlatformOnly</c> permissions.
/// - Non-system-protected callers have template <c>RecordScope</c> clamped to their own ceiling.
/// </summary>
public sealed class RoleTemplateProvisioningTests
{
    private static List<Permission> BuildSampleCrmCatalog() =>
        [
            new Permission
            {
                Id = Guid.NewGuid(),
                Resource = "workspaces.crm.access",
                Action = "view",
                Category = "CRM",
            },
            new Permission
            {
                Id = Guid.NewGuid(),
                Resource = "crm.leads",
                Action = "read",
                Category = "CRM",
            },
            new Permission
            {
                Id = Guid.NewGuid(),
                Resource = "crm.leads",
                Action = "update",
                Category = "CRM",
            },
            new Permission
            {
                Id = Guid.NewGuid(),
                Resource = "crm.opportunities",
                Action = "read",
                Category = "CRM",
            },
            new Permission
            {
                Id = Guid.NewGuid(),
                Resource = "crm.opportunities",
                Action = "update",
                Category = "CRM",
            },
            new Permission
            {
                Id = Guid.NewGuid(),
                Resource = "crm.accounts",
                Action = "read",
                Category = "CRM",
            },
            new Permission
            {
                Id = Guid.NewGuid(),
                Resource = "crm.records",
                Action = "assign",
                Category = "CRM",
            },
            new Permission
            {
                Id = Guid.NewGuid(),
                Resource = "crm.approvals",
                Action = "decide",
                Category = "CRM",
            },
            new Permission
            {
                Id = Guid.NewGuid(),
                Resource = "crm.settings",
                Action = "manage",
                Category = "CRM",
            },
            new Permission
            {
                Id = Guid.NewGuid(),
                Resource = "crm.pipelines",
                Action = "restricted.override",
                Category = "CRM",
            },
            new Permission
            {
                Id = Guid.NewGuid(),
                Resource = "crm.internal",
                Action = "platform_debug",
                Category = "CRM",
                PlatformOnly = true,
            },
        ];

    private static IIdEncryptionService BuildEncryptor()
    {
        var enc = Substitute.For<IIdEncryptionService>();
        enc.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc_{ci.Arg<Guid>():N}");
        enc.TryDecrypt(Arg.Any<string>())
            .Returns(ci =>
            {
                var raw = ci.Arg<string>();
                if (
                    raw.StartsWith("enc_", StringComparison.Ordinal)
                    && Guid.TryParse(raw[4..], out var g)
                )
                    return g;
                return null;
            });
        return enc;
    }

    [Fact]
    public async Task GetRoleTemplates_FiltersByTenantEditionFeatureFlag()
    {
        var tenantId = Guid.NewGuid();
        var catalog = BuildSampleCrmCatalog();
        var permRepo = Substitute.For<IPermissionRepository>();
        permRepo.GetAllAsync(Arg.Any<CancellationToken>()).Returns(catalog);

        var tenantPermRepo = Substitute.For<ITenantPermissionRepository>();
        tenantPermRepo
            .GetPermissionIdsForTenantAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(catalog.Where(p => !p.PlatformOnly).Select(p => p.Id).ToList());

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(true);
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.IsMembershipContext.Returns(true);

        var featureChecker = Substitute.For<IFeatureChecker>();

        // 1. Edition WITHOUT CRM.Enabled -> 0 CRM templates returned
        featureChecker
            .IsEnabledAsync(tenantId, "CRM.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);

        var handler = new GetRoleTemplatesQueryHandler(
            permRepo,
            tenantPermRepo,
            currentUser,
            featureChecker
        );
        var disabledRes = await handler.Handle(
            new GetRoleTemplatesQuery("CRM"),
            CancellationToken.None
        );
        disabledRes.IsSuccess.Should().BeTrue();
        disabledRes.Value.Should().BeEmpty();

        // 2. Edition WITH CRM.Enabled -> all 5 curated CRM templates returned with live matched counts
        featureChecker
            .IsEnabledAsync(tenantId, "CRM.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);

        var enabledRes = await handler.Handle(
            new GetRoleTemplatesQuery("CRM"),
            CancellationToken.None
        );
        enabledRes.IsSuccess.Should().BeTrue();
        enabledRes.Value.Should().HaveCount(5);
        enabledRes.Value.Select(t => t.Key).Should().Contain("crm_sales_rep_private");
        enabledRes.Value.Select(t => t.Key).Should().Contain("crm_sales_manager");
        enabledRes.Value.Select(t => t.Key).Should().Contain("crm_ops_admin");
        enabledRes.Value.Should().OnlyContain(t => t.MatchedPermissionCount > 0);
    }

    [Fact]
    public async Task CreateRoleFromTemplate_BlocksUnentitledEdition_AndClampsRecordScopesToCallerCeiling()
    {
        var tenantId = Guid.NewGuid();
        var catalog = BuildSampleCrmCatalog();
        var permRepo = Substitute.For<IPermissionRepository>();
        permRepo.GetAllAsync(Arg.Any<CancellationToken>()).Returns(catalog);

        var tenantPermRepo = Substitute.For<ITenantPermissionRepository>();
        tenantPermRepo
            .GetPermissionIdsForTenantAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(catalog.Select(p => p.Id).ToList()); // even if platform-only was somehow present, handler strips PlatformOnly

        var featureChecker = Substitute.For<IFeatureChecker>();
        var enc = BuildEncryptor();
        var mediator = Substitute.For<ISender>();
        CreateRoleCommand? capturedCreate = null;
        mediator
            .Send(Arg.Do<CreateRoleCommand>(c => capturedCreate = c), Arg.Any<CancellationToken>())
            .Returns(Result.Success("enc_new_role"));

        // Non-system-protected caller who holds CRM permissions but is capped at "team" for crm.opportunities.read
        var caller = Substitute.For<ICurrentUser>();
        caller.IsAuthenticated.Returns(true);
        caller.IsSystemProtectedAdmin.Returns(false);
        caller.TenantId.Returns(tenantId);
        caller.EffectiveTenantId.Returns(tenantId);
        caller.Permissions.Returns(catalog.Select(p => $"{p.Resource}.{p.Action}").ToList());
        caller.PermissionRecordScopes.Returns(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["crm.opportunities.read"] = RecordScopeNames.Team,
                ["crm.leads.read"] = RecordScopeNames.TenantAll,
            }
        );

        var handler = new CreateRoleFromTemplateCommandHandler(
            mediator,
            permRepo,
            tenantPermRepo,
            enc,
            caller,
            featureChecker
        );

        // 1. Disabled CRM feature -> Forbidden
        featureChecker
            .IsEnabledAsync(tenantId, "CRM.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);
        var blocked = await handler.Handle(
            new CreateRoleFromTemplateCommand("crm_ops_admin") { StepUpToken = "sudo-token" },
            CancellationToken.None
        );
        blocked.IsFailure.Should().BeTrue();
        blocked.Error.Code.Should().Be("FeatureNotEnabled");

        // 2. Enabled CRM feature -> delegates CreateRoleCommand with PlatformOnly stripped and RecordScope clamped!
        featureChecker
            .IsEnabledAsync(tenantId, "CRM.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        var ok = await handler.Handle(
            new CreateRoleFromTemplateCommand("crm_ops_admin", NameEn: "Regional RevOps")
            {
                StepUpToken = "sudo-token",
            },
            CancellationToken.None
        );

        ok.IsSuccess.Should().BeTrue();
        capturedCreate.Should().NotBeNull();
        capturedCreate!.NameEn.Should().Be("Regional RevOps");
        capturedCreate.StepUpToken.Should().Be("sudo-token");
        capturedCreate.Permissions.Should().NotBeNull();

        var platformPermEncId = enc.Encrypt(catalog.Single(p => p.PlatformOnly).Id);
        capturedCreate.Permissions!.Should().NotContain(a => a.PermissionId == platformPermEncId);

        // crm.opportunities.read MUST be clamped from tenant_all down to caller's "team" ceiling
        var oppReadEncId = enc.Encrypt(
            catalog.Single(p => p.Resource == "crm.opportunities" && p.Action == "read").Id
        );
        capturedCreate
            .Permissions!.Single(a => a.PermissionId == oppReadEncId)
            .RecordScope.Should()
            .Be(RecordScopeNames.Team);

        // crm.leads.read stays tenant_all because caller holds tenant_all
        var leadsReadEncId = enc.Encrypt(
            catalog.Single(p => p.Resource == "crm.leads" && p.Action == "read").Id
        );
        capturedCreate
            .Permissions!.Single(a => a.PermissionId == leadsReadEncId)
            .RecordScope.Should()
            .Be(RecordScopeNames.TenantAll);
    }
}
