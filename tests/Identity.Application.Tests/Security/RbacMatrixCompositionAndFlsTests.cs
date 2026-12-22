using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests.Security;

/// <summary>
/// Regression and adversarial tests for multi-role RBAC composition (<c>MR-01..MR-06</c>),
/// read-only vs. write-only FLS preference, additive <see cref="UserGroupRestriction"/> unioning,
/// and PAT capability filtering under dotted group restrictions.
/// </summary>
public sealed class RbacMatrixCompositionAndFlsTests
{
    private static readonly IReadOnlyDictionary<string, string> KnownCodeToResource =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["crm.opportunities.read"] = "crm.opportunities",
            ["crm.opportunities.view"] = "crm.opportunities",
            ["crm.opportunities.update"] = "crm.opportunities",
            ["crm.opportunities.export"] = "crm.opportunities",
            ["employment-records.view"] = "employment-records",
            ["finance.payments.view"] = "finance.payments",
            ["admins.view"] = "admins",
            ["parties.view"] = "parties",
        };

    private static readonly IReadOnlySet<string> KnownResources = new HashSet<string>(
        ["crm.opportunities", "employment-records", "finance.payments", "admins", "parties"],
        StringComparer.OrdinalIgnoreCase
    );

    [Fact]
    public async Task MultiRoleComposition_MR01_Through_MR05_EnforcesCrossResourceIsolationIntersectionGroupUnionAndPatExclusion()
    {
        var salesRepRoleId = Guid.NewGuid();
        var hrCoordRoleId = Guid.NewGuid();
        var crmManagerRoleId = Guid.NewGuid();

        // MR-01: CRM Sales Rep + HR Coordinator -> isolated per-resource restrictions preserved
        var mr01 = FieldLevelSecurityMergeHelper.ComputeEffectiveRestrictedFields(
            [
                new RoleFieldRestrictionGrant(
                    salesRepRoleId,
                    "crm.opportunities",
                    "read",
                    "[\"estimatedAmount\",\"closeNotes\",\"approvalEvidenceRef\"]"
                ),
                new RoleFieldRestrictionGrant(
                    hrCoordRoleId,
                    "employment-records",
                    "view",
                    "[\"startDate\",\"endDate\",\"employmentType\"]"
                ),
            ],
            groupRestrictions: null,
            KnownCodeToResource,
            KnownResources
        );
        mr01["crm.opportunities"]
            .Should()
            .BeEquivalentTo(["estimatedAmount", "closeNotes", "approvalEvidenceRef"]);
        mr01["employment-records"]
            .Should()
            .BeEquivalentTo(["startDate", "endDate", "employmentType"]);

        // MR-04: Sales Rep (restricted) + CRM Manager (unrestricted read) -> intersection unrestricts
        var mr04 = FieldLevelSecurityMergeHelper.ComputeEffectiveRestrictedFields(
            [
                new RoleFieldRestrictionGrant(
                    salesRepRoleId,
                    "crm.opportunities",
                    "read",
                    "[\"estimatedAmount\",\"closeNotes\",\"approvalEvidenceRef\"]"
                ),
                new RoleFieldRestrictionGrant(crmManagerRoleId, "crm.opportunities", "read", "[]"),
            ],
            groupRestrictions: null,
            KnownCodeToResource,
            KnownResources
        );
        mr04.Should().NotContainKey("crm.opportunities");

        // MR-05: CRM Manager (unrestricted) + GRP_SCRIPE_PII_MASKED additive union forces all 5 dotted caps
        var piiOverlay = new List<KeyValuePair<string, string>>
        {
            new(
                "crm.opportunities",
                "[\"estimatedAmount\",\"directCreateRationale\",\"closeNotes\",\"approvalEvidenceRef\"]"
            ),
            new("admins", "[\"phoneNumber\",\"email\",\"notes\",\"lastLoginAt\"]"),
            new("parties", "[\"linkedAdminId\",\"linkedCustomerAccountId\"]"),
            new("finance.payments", "[\"externalReference\",\"reason\"]"),
            new("employment-records", "[\"startDate\",\"endDate\",\"employmentType\"]"),
        };

        var mr05 = FieldLevelSecurityMergeHelper.ComputeEffectiveRestrictedFields(
            [new RoleFieldRestrictionGrant(crmManagerRoleId, "crm.opportunities", "read", "[]")],
            piiOverlay,
            KnownCodeToResource,
            KnownResources
        );
        mr05["crm.opportunities"]
            .Should()
            .BeEquivalentTo([
                "estimatedAmount",
                "directCreateRationale",
                "closeNotes",
                "approvalEvidenceRef",
            ]);
        mr05["admins"].Should().BeEquivalentTo(["phoneNumber", "email", "notes", "lastLoginAt"]);
        mr05["parties"].Should().BeEquivalentTo(["linkedAdminId", "linkedCustomerAccountId"]);
        mr05["finance.payments"].Should().BeEquivalentTo(["externalReference", "reason"]);
        mr05["employment-records"]
            .Should()
            .BeEquivalentTo(["startDate", "endDate", "employmentType"]);

        // MR-05 PAT capability exclusion: dotted UserGroupRestrictions block PAT export even if RestrictedFields cache is empty
        var tenantId = Guid.NewGuid();
        var oppPerm = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "crm.opportunities",
            Action = "read",
            IsActive = true,
        };
        var leadPerm = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "crm.leads",
            Action = "read",
            IsActive = true,
        };
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            AdminRoles =
            [
                new UserRole
                {
                    IsActive = true,
                    Role = new Role
                    {
                        Id = crmManagerRoleId,
                        TenantId = tenantId,
                        RolePermissions =
                        [
                            new RolePermission { Permission = oppPerm },
                            new RolePermission { Permission = leadPerm },
                        ],
                    },
                },
            ],
            GroupRestrictions = [("crm.opportunities", "[\"estimatedAmount\"]")],
        };
        var permRepo = Substitute.For<IPermissionRepository>();
        permRepo
            .GetFilteredAsync(null, null, Arg.Any<CancellationToken>())
            .Returns([oppPerm, leadPerm]);
        permRepo.GetPlatformOnlyCodesAsync(Arg.Any<CancellationToken>()).Returns([]);
        var tenantPermRepo = Substitute.For<ITenantPermissionRepository>();
        tenantPermRepo
            .GetPermissionIdsForTenantAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns([oppPerm.Id, leadPerm.Id]);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.RestrictedFields.Returns(new Dictionary<string, List<string>>());

        var caps = await AccountScopePolicyHelper.ResolveCallerCapabilitiesAsync(
            admin,
            currentUser,
            permRepo,
            tenantPermRepo,
            CancellationToken.None
        );
        caps.EffectivePermissions.Should().Contain("crm.leads.read");
        caps.EffectivePermissions.Should().NotContain("crm.opportunities.read");
    }

    [Fact]
    public void ReadOnlyVsWriteOnlyRoleFls_MR06_PreventsWriteOnlyRoleFromClearingReadRestrictions()
    {
        var readRoleId = Guid.NewGuid();
        var writeRoleId = Guid.NewGuid();
        var exportRoleId = Guid.NewGuid();

        // MR-06 forward ordering: Read role restricts estimatedAmount; Write-only role has []
        var forward = FieldLevelSecurityMergeHelper.ComputeEffectiveRestrictedFields(
            [
                new RoleFieldRestrictionGrant(
                    readRoleId,
                    "crm.opportunities",
                    "read",
                    "[\"estimatedAmount\",\"discountPercent\"]"
                ),
                new RoleFieldRestrictionGrant(writeRoleId, "crm.opportunities", "update", "[]"),
            ],
            groupRestrictions: null,
            KnownCodeToResource,
            KnownResources
        );
        forward["crm.opportunities"]
            .Should()
            .BeEquivalentTo(["estimatedAmount", "discountPercent"]);

        // MR-06 reverse ordering: Write-only role appears first -> still cannot clear read FLS
        var reversed = FieldLevelSecurityMergeHelper.ComputeEffectiveRestrictedFields(
            [
                new RoleFieldRestrictionGrant(writeRoleId, "crm.opportunities", "update", "[]"),
                new RoleFieldRestrictionGrant(
                    readRoleId,
                    "crm.opportunities",
                    "read",
                    "[\"estimatedAmount\"]"
                ),
            ],
            groupRestrictions: null,
            KnownCodeToResource,
            KnownResources
        );
        reversed["crm.opportunities"].Should().BeEquivalentTo(["estimatedAmount"]);

        // Two read-capable roles intersect cleanly (read + export -> common field only)
        var dualRead = FieldLevelSecurityMergeHelper.ComputeEffectiveRestrictedFields(
            [
                new RoleFieldRestrictionGrant(
                    readRoleId,
                    "crm.opportunities",
                    "read",
                    "[\"estimatedAmount\",\"closeNotes\"]"
                ),
                new RoleFieldRestrictionGrant(
                    exportRoleId,
                    "crm.opportunities",
                    "export",
                    "[\"estimatedAmount\"]"
                ),
            ],
            groupRestrictions: null,
            KnownCodeToResource,
            KnownResources
        );
        dualRead["crm.opportunities"].Should().BeEquivalentTo(["estimatedAmount"]);

        // Fallback when ONLY write-capable roles exist: intersects participating write roles
        var writeOnly = FieldLevelSecurityMergeHelper.ComputeEffectiveRestrictedFields(
            [
                new RoleFieldRestrictionGrant(
                    writeRoleId,
                    "crm.opportunities",
                    "create",
                    "[\"estimatedAmount\",\"closeNotes\"]"
                ),
                new RoleFieldRestrictionGrant(
                    exportRoleId,
                    "crm.opportunities",
                    "update",
                    "[\"estimatedAmount\"]"
                ),
            ],
            groupRestrictions: null,
            KnownCodeToResource,
            KnownResources
        );
        writeOnly["crm.opportunities"].Should().BeEquivalentTo(["estimatedAmount"]);
    }
}
