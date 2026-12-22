using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.DataExchange;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.DataExchange;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Identity.Application.Tests.DataExchange;

public sealed class IdentityProvidersHardeningTests
{
    private static DataExchangeExecutionContext CreateContext(
        Guid tenantId,
        Guid actorId,
        DataExchangeImportMode mode,
        IEnumerable<string> mappedFields,
        DataExchangeIdentityOnboardingMode onboardingMode =
            DataExchangeIdentityOnboardingMode.StagedPendingInvite
    ) =>
        new(
            TenantId: tenantId,
            ActorUserId: actorId,
            JobId: Guid.NewGuid(),
            Mode: mode,
            MappedFields: mappedFields.ToHashSet(StringComparer.OrdinalIgnoreCase),
            OnboardingMode: onboardingMode,
            AllowCreateMissingLookups: false,
            TimeZoneId: null,
            CancellationToken: CancellationToken.None
        );

    [Fact]
    public async Task AdminProvider_PreloadsRoleAssignabilityOncePerChunk_HandlesSoftDeletedCollisions_SyncsRolesAndGroups_AndQueuesEmails()
    {
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        await using var db = IdentityTestDbContextFactory.Create(tenantId);

        db.Tenants.Add(
            new Tenant
            {
                Id = tenantId,
                Code = "ahly",
                Name = "Al Ahly SC",
                IsActive = true,
            }
        );

        var permView = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "crm.leads",
            Action = "view",
            NameEn = "View Leads",
        };
        var permEdit = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "crm.leads",
            Action = "edit",
            NameEn = "Edit Leads",
        };
        db.Permissions.AddRange(permView, permEdit);

        var callerRole = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Code = "TENANT_MANAGER",
            NameEn = "Tenant Manager",
            NameAr = "مدير المستأجر",
            Priority = 10,
            RolePermissions =
            [
                new RolePermission
                {
                    Id = Guid.NewGuid(),
                    PermissionId = permView.Id,
                    Permission = permView,
                },
                new RolePermission
                {
                    Id = Guid.NewGuid(),
                    PermissionId = permEdit.Id,
                    Permission = permEdit,
                },
            ],
        };
        var roleA = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Code = "OPS_STAFF",
            NameEn = "Ops Staff",
            NameAr = "فريق العمليات",
            Priority = 50,
            RolePermissions =
            [
                new RolePermission
                {
                    Id = Guid.NewGuid(),
                    PermissionId = permView.Id,
                    Permission = permView,
                },
            ],
        };
        var roleB = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Code = "SALES_STAFF",
            NameEn = "Sales Staff",
            NameAr = "فريق المبيعات",
            Priority = 60,
            RolePermissions =
            [
                new RolePermission
                {
                    Id = Guid.NewGuid(),
                    PermissionId = permEdit.Id,
                    Permission = permEdit,
                },
            ],
        };
        db.Roles.AddRange(callerRole, roleA, roleB);

        var groupA = new UserGroup
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Code = "GRP_A",
            NameEn = "Group A",
            NameAr = "مجموعة أ",
            IsActive = true,
        };
        var groupB = new UserGroup
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Code = "GRP_B",
            NameEn = "Group B",
            NameAr = "مجموعة ب",
            IsActive = true,
        };
        db.UserGroups.AddRange(groupA, groupB);

        var callerAdmin = new global::Identity.Domain.Entities.User
        {
            Id = actorId,
            TenantId = tenantId,
            Username = "ahly_caller",
            Email = "caller@ahly.club",
            PasswordHash = "HASH",
            IsActive = true,
            UserRoles =
            [
                new UserRole
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    RoleId = callerRole.Id,
                    Role = callerRole,
                    IsActive = true,
                },
            ],
        };

        // Soft-deleted admin holding archived@ahly.club
        var softDeletedAdmin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Username = "ahly_archived",
            Email = "archived@ahly.club",
            PasswordHash = "HASH",
            IsDeleted = true,
            DeletedAt = DateTime.UtcNow,
        };
        db.Users.AddRange(callerAdmin, softDeletedAdmin);
        await db.SaveChangesAsync();

        var roleRepo = Substitute.For<IRoleRepository>();
        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo.GetWithRolesAsync(actorId, Arg.Any<CancellationToken>()).Returns(callerAdmin);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(actorId);
        currentUser.TenantId.Returns(tenantId);
        currentUser.IsSystemProtectedAdmin.Returns(false);

        var hasher = Substitute.For<IPasswordHasher>();
        hasher.Hash(Arg.Any<string>()).Returns("HASHED");
        var emailSender = Substitute.For<IEmailSender>();
        var urlResolver = Substitute.For<ITenantUrlResolver>();
        urlResolver
            .GetTenantUrlAsync(tenantId, "ahly", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns("https://ahly.scripe.org/setup");
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        var emailQueue = Substitute.For<IEmailQueue>();

        var provider = new AdminDataExchangeProvider(
            db,
            roleRepo,
            adminRepo,
            currentUser,
            hasher,
            emailSender,
            urlResolver,
            localizer,
            NullLogger<AdminDataExchangeProvider>.Instance,
            emailQueue
        );

        var insertCtx = CreateContext(
            tenantId,
            actorId,
            DataExchangeImportMode.Insert,
            ["Username", "Email", "RoleCodes", "UserGroupCodes"],
            DataExchangeIdentityOnboardingMode.ThrottledActivationEmails
        );

        var rows = new[]
        {
            new DataExchangeRowPayload(
                "Admins",
                2,
                null,
                new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Username"] = "staff1",
                    ["Email"] = "staff1@ahly.club",
                    ["RoleCodes"] = "OPS_STAFF",
                    ["UserGroupCodes"] = "GRP_A",
                },
                new()
            ),
            new DataExchangeRowPayload(
                "Admins",
                3,
                null,
                new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Username"] = "staff2",
                    ["Email"] = "staff2@ahly.club",
                    ["RoleCodes"] = "OPS_STAFF,SALES_STAFF",
                    ["UserGroupCodes"] = "GRP_A,GRP_B",
                },
                new()
            ),
            new DataExchangeRowPayload(
                "Admins",
                4,
                null,
                new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Username"] = "new_archived",
                    ["Email"] = "archived@ahly.club", // Collides with soft-deleted admin!
                    ["RoleCodes"] = "OPS_STAFF",
                },
                new()
            ),
        };

        var res = await provider.ExecuteChunkAsync(rows, insertCtx);
        res.ConfirmedNewCount.Should().Be(2);
        res.Outcomes.Single(o => o.RowNumber == 4).Success.Should().BeFalse();
        res.Outcomes.Single(o => o.RowNumber == 4)
            .ErrorCode.Should()
            .Be("UNIQUE_CONSTRAINT_UNAVAILABLE");

        // Preloaded ONCE per chunk instead of per row!
        await adminRepo.Received(1).GetWithRolesAsync(actorId, Arg.Any<CancellationToken>());
        await emailQueue
            .Received(2)
            .QueueEmailAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>());
        emailSender.DidNotReceiveWithAnyArgs().ForRole(default);

        // Update staff2 replacing OPS_STAFF,SALES_STAFF -> SALES_STAFF only and GRP_A,GRP_B -> GRP_B only
        var updateCtx = CreateContext(
            tenantId,
            actorId,
            DataExchangeImportMode.Update,
            ["Email", "RoleCodes", "UserGroupCodes"]
        );
        var updateRow = new DataExchangeRowPayload(
            "Admins",
            2,
            null,
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["Email"] = "staff2@ahly.club",
                ["RoleCodes"] = "SALES_STAFF",
                ["UserGroupCodes"] = "GRP_B",
            },
            new()
        );
        var updRes = await provider.ExecuteChunkAsync([updateRow], updateCtx);
        updRes.Outcomes[0].Success.Should().BeTrue();

        var staff2 = await db
            .Users.IgnoreQueryFilters()
            .Include(a => a.UserRoles)
            .Include(a => a.UserGroupMemberships)
            .SingleAsync(a => a.Email == "staff2@ahly.club");

        staff2
            .UserRoles.Where(ar => !ar.IsDeleted && ar.IsActive)
            .Select(ar => ar.RoleId)
            .Should()
            .BeEquivalentTo([roleB.Id]);
        staff2
            .UserGroupMemberships.Where(aug => !aug.IsDeleted && aug.IsActive)
            .Select(aug => aug.UserGroupId)
            .Should()
            .BeEquivalentTo([groupB.Id]);

        // Restricted Email excluded from Search oracle
        var restrictedRows = new List<IReadOnlyDictionary<string, string?>>();
        await foreach (
            var r in provider.ExportRowsAsync(
                new DataExchangeExportQuery(
                    TenantId: tenantId,
                    Search: "staff1@ahly.club",
                    SelectedColumns: ["Id", "Username", "Email"],
                    Filters: null,
                    RestrictedFields: new HashSet<string>(
                        ["Email"],
                        StringComparer.OrdinalIgnoreCase
                    )
                )
            )
        )
        {
            restrictedRows.Add(r);
        }
        restrictedRows.Should().BeEmpty();
    }

    [Fact]
    public async Task UserProvider_RejectsBlankEmailUnderThrottledInvites_EnforcesEmailMax100_QueuesEmails_AndExcludesRestrictedSearch()
    {
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        await using var db = IdentityTestDbContextFactory.Create(tenantId);

        db.Tenants.Add(
            new Tenant
            {
                Id = tenantId,
                Code = "zamalek",
                Name = "Zamalek SC",
                IsActive = true,
            }
        );
        await db.SaveChangesAsync();

        var hasher = Substitute.For<IPasswordHasher>();
        hasher.Hash(Arg.Any<string>()).Returns("HASHED_PW");
        var emailSender = Substitute.For<IEmailSender>();
        var urlResolver = Substitute.For<ITenantUrlResolver>();
        urlResolver
            .GetTenantUrlAsync(tenantId, "zamalek", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns("https://zamalek.scripe.org/setup");
        var emailQueue = Substitute.For<IEmailQueue>();

        var provider = new CustomerAccountDataExchangeProvider(
            db,
            hasher,
            emailSender,
            urlResolver,
            NullLogger<CustomerAccountDataExchangeProvider>.Instance,
            emailQueue
        );

        var throttledCtx = CreateContext(
            tenantId,
            actorId,
            DataExchangeImportMode.Insert,
            ["Username", "Email"],
            DataExchangeIdentityOnboardingMode.ThrottledActivationEmails
        );

        var blankEmailRow = new DataExchangeRowPayload(
            "Users",
            2,
            null,
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["Username"] = "member.noemail",
                ["Email"] = "",
            },
            new()
        );

        (await provider.ValidateRowAsync(blankEmailRow, throttledCtx))
            .Should()
            .Contain(e => e.ColumnKey == "Email" && e.ErrorCode == "REQUIRED_FIELD");

        var validInviteRow = new DataExchangeRowPayload(
            "Users",
            3,
            null,
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["Username"] = "member.valid",
                ["Email"] = "member.valid@zamalek.sc",
            },
            new()
        );

        var execRes = await provider.ExecuteChunkAsync(
            [blankEmailRow, validInviteRow],
            throttledCtx
        );
        execRes.ConfirmedNewCount.Should().Be(1);
        execRes.Outcomes.Single(o => o.RowNumber == 2).ErrorCode.Should().Be("REQUIRED_FIELD");
        await emailQueue
            .Received(1)
            .QueueEmailAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>());

        // Restricted Email excluded from User export Search
        var leaked = new List<IReadOnlyDictionary<string, string?>>();
        await foreach (
            var r in provider.ExportRowsAsync(
                new DataExchangeExportQuery(
                    TenantId: tenantId,
                    Search: "member.valid@zamalek.sc",
                    SelectedColumns: ["Id", "Username", "Email"],
                    Filters: null,
                    RestrictedFields: new HashSet<string>(
                        ["Email"],
                        StringComparer.OrdinalIgnoreCase
                    )
                )
            )
        )
        {
            leaked.Add(r);
        }
        leaked.Should().BeEmpty();
    }

    [Fact]
    public async Task AdminProvider_MembershipContext_UsesEffectiveMembershipRoleNotHomeRoles_AndHonorsPermissionNarrowing()
    {
        var homeTenantId = Guid.NewGuid();
        var foreignTenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        await using var db = IdentityTestDbContextFactory.Create(foreignTenantId);

        db.Tenants.AddRange(
            new Tenant
            {
                Id = homeTenantId,
                Code = "home",
                Name = "Home Club",
                IsActive = true,
            },
            new Tenant
            {
                Id = foreignTenantId,
                Code = "foreign",
                Name = "Foreign Club",
                IsActive = true,
            }
        );

        var permAdminsCreate = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "users",
            Action = "create",
            NameEn = "Create Admins",
            IsActive = true,
        };
        var permLeadsEdit = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "crm.leads",
            Action = "edit",
            NameEn = "Edit Leads",
            IsActive = true,
        };
        db.Permissions.AddRange(permAdminsCreate, permLeadsEdit);

        var homeOwnerRole = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = homeTenantId,
            Code = "HOME_OWNER",
            NameEn = "Home Owner",
            NameAr = "مالك",
            Priority = 10,
            IsActive = true,
            RolePermissions =
            [
                new RolePermission
                {
                    Id = Guid.NewGuid(),
                    PermissionId = permAdminsCreate.Id,
                    Permission = permAdminsCreate,
                },
                new RolePermission
                {
                    Id = Guid.NewGuid(),
                    PermissionId = permLeadsEdit.Id,
                    Permission = permLeadsEdit,
                },
            ],
        };
        var foreignMemberRole = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = foreignTenantId,
            Code = "FOREIGN_OPS",
            NameEn = "Foreign Ops",
            NameAr = "عمليات",
            Priority = 50,
            IsActive = true,
            RolePermissions =
            [
                new RolePermission
                {
                    Id = Guid.NewGuid(),
                    PermissionId = permAdminsCreate.Id,
                    Permission = permAdminsCreate,
                },
            ],
        };
        var foreignHigherRole = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = foreignTenantId,
            Code = "FOREIGN_DIRECTOR",
            NameEn = "Foreign Director",
            NameAr = "مدير",
            Priority = 20,
            IsActive = true,
            RolePermissions =
            [
                new RolePermission
                {
                    Id = Guid.NewGuid(),
                    PermissionId = permAdminsCreate.Id,
                    Permission = permAdminsCreate,
                },
            ],
        };
        var foreignSiblingPermRole = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = foreignTenantId,
            Code = "FOREIGN_CRM_EDITOR",
            NameEn = "Foreign CRM",
            NameAr = "مبيعات",
            Priority = 60,
            IsActive = true,
            RolePermissions =
            [
                new RolePermission
                {
                    Id = Guid.NewGuid(),
                    PermissionId = permLeadsEdit.Id,
                    Permission = permLeadsEdit,
                },
            ],
        };
        var foreignAllowedSubsetRole = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = foreignTenantId,
            Code = "FOREIGN_JUNIOR_ADMIN",
            NameEn = "Foreign Junior",
            NameAr = "مشرف",
            Priority = 70,
            IsActive = true,
            RolePermissions =
            [
                new RolePermission
                {
                    Id = Guid.NewGuid(),
                    PermissionId = permAdminsCreate.Id,
                    Permission = permAdminsCreate,
                },
            ],
        };
        db.Roles.AddRange(
            homeOwnerRole,
            foreignMemberRole,
            foreignHigherRole,
            foreignSiblingPermRole,
            foreignAllowedSubsetRole
        );

        var callerAdmin = new global::Identity.Domain.Entities.User
        {
            Id = actorId,
            TenantId = homeTenantId,
            Username = "home_owner",
            Email = "owner@home.club",
            PasswordHash = "HASH",
            IsActive = true,
            UserRoles =
            [
                new UserRole
                {
                    Id = Guid.NewGuid(),
                    TenantId = homeTenantId,
                    RoleId = homeOwnerRole.Id,
                    Role = homeOwnerRole,
                    IsActive = true,
                    InheritToChildren = false,
                },
            ],
        };
        db.Users.Add(callerAdmin);
        db.TenantMemberships.Add(
            new TenantMembership
            {
                Id = Guid.NewGuid(),
                UserId = actorId,
                MemberTenantId = foreignTenantId,
                EffectiveRoleCode = "FOREIGN_OPS",
                IsActive = true,
            }
        );
        await db.SaveChangesAsync();

        var roleRepo = Substitute.For<IRoleRepository>();
        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo.GetWithRolesAsync(actorId, Arg.Any<CancellationToken>()).Returns(callerAdmin);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(actorId);
        currentUser.TenantId.Returns(foreignTenantId);
        currentUser.IsMembershipContext.Returns(true);
        currentUser.IsSystemProtectedAdmin.Returns(false);
        currentUser.Permissions.Returns(["users.create"]);

        var hasher = Substitute.For<IPasswordHasher>();
        hasher.Hash(Arg.Any<string>()).Returns("HASHED");
        var emailSender = Substitute.For<IEmailSender>();
        var urlResolver = Substitute.For<ITenantUrlResolver>();
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        localizer[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        var emailQueue = Substitute.For<IEmailQueue>();

        var provider = new AdminDataExchangeProvider(
            db,
            roleRepo,
            adminRepo,
            currentUser,
            hasher,
            emailSender,
            urlResolver,
            localizer,
            NullLogger<AdminDataExchangeProvider>.Instance,
            emailQueue
        );

        var ctx = CreateContext(
            foreignTenantId,
            actorId,
            DataExchangeImportMode.Insert,
            ["Username", "Email", "RoleCodes"]
        );

        var escalatedPriorityRow = new DataExchangeRowPayload(
            "Admins",
            2,
            null,
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["Username"] = "esc_priority",
                ["Email"] = "esc_priority@foreign.club",
                ["RoleCodes"] = "FOREIGN_DIRECTOR",
            },
            new()
        );
        var escalatedPermRow = new DataExchangeRowPayload(
            "Admins",
            3,
            null,
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["Username"] = "esc_perm",
                ["Email"] = "esc_perm@foreign.club",
                ["RoleCodes"] = "FOREIGN_CRM_EDITOR",
            },
            new()
        );
        var validRow = new DataExchangeRowPayload(
            "Admins",
            4,
            null,
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["Username"] = "valid_junior",
                ["Email"] = "valid_junior@foreign.club",
                ["RoleCodes"] = "FOREIGN_JUNIOR_ADMIN",
            },
            new()
        );

        var result = await provider.ExecuteChunkAsync(
            [escalatedPriorityRow, escalatedPermRow, validRow],
            ctx
        );
        result.Outcomes.Single(o => o.RowNumber == 2).Success.Should().BeFalse();
        result.Outcomes.Single(o => o.RowNumber == 2).ErrorCode.Should().Be("ROLE_FORBIDDEN");
        result.Outcomes.Single(o => o.RowNumber == 3).Success.Should().BeFalse();
        result.Outcomes.Single(o => o.RowNumber == 3).ErrorCode.Should().Be("ROLE_FORBIDDEN");
        result.Outcomes.Single(o => o.RowNumber == 4).Success.Should().BeTrue();
    }
}
