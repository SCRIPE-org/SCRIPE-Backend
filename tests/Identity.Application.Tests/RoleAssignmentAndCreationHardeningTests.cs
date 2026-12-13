using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Behaviors;
using Identity.Application.Commands.Role;
using Identity.Application.DTOs.Auth;
using Identity.Application.DTOs.Role;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Events;
using Identity.Domain.Interfaces;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using TestCommon.Authorization;
using RoleEntity = Identity.Domain.Entities.Role;

namespace Identity.Application.Tests;

/// <summary>
/// Regression suite for transactional fail-closed role permission assignment, restricted-field
/// normalization, scope/FLS diff auditing, and optional permission-aware role creation with
/// conditional strict Sudo elevation.
/// </summary>
public sealed class RoleAssignmentAndCreationHardeningTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid PermViewCrmId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid PermEditLeadsId = Guid.Parse(
        "22222222-2222-2222-2222-222222222222"
    );
    private static readonly Guid RoleId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private static ILocalizer CreateLocalizer()
    {
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        l[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        l.Entity(Arg.Any<string>()).Returns(ci => ci.Arg<string>());
        l.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");
        return l;
    }

    private static Permission CrmViewPermission(bool platformOnly = false) =>
        new()
        {
            Id = PermViewCrmId,
            Resource = "crm",
            Action = "view",
            PlatformOnly = platformOnly,
        };

    private static Permission LeadsEditPermission(bool platformOnly = false) =>
        new()
        {
            Id = PermEditLeadsId,
            Resource = "leads",
            Action = "edit",
            PlatformOnly = platformOnly,
        };

    private static (
        AssignPermissionsToRoleCommandHandler Handler,
        IRoleRepository RoleRepo,
        IPermissionRepository PermRepo,
        IRolePermissionRepository RolePermRepo,
        ITenantPermissionRepository TenantPermRepo,
        IIdentityUnitOfWork UnitOfWork,
        IRoleAuditService RoleAudit,
        IAdminPermissionCache PermCache,
        ICacheService Cache,
        IAuditService SecurityAudit,
        ICustomFieldRequiredFieldsQuery RequiredFields
    ) CreateAssignFixture(RoleEntity role, ICurrentUser caller)
    {
        var roleRepo = Substitute.For<IRoleRepository>();
        var permRepo = Substitute.For<IPermissionRepository>();
        var rolePermRepo = Substitute.For<IRolePermissionRepository>();
        var tenantPermRepo = Substitute.For<ITenantPermissionRepository>();
        var enc = Substitute.For<IIdEncryptionService>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var roleAudit = Substitute.For<IRoleAuditService>();
        var guardian = Substitute.For<ITenantGuardianService>();
        var permCache = Substitute.For<IAdminPermissionCache>();
        var cache = Substitute.For<ICacheService>();
        var reqFields = Substitute.For<ICustomFieldRequiredFieldsQuery>();
        var secAudit = Substitute.For<IAuditService>();

        enc.TryDecrypt("enc-role").Returns(role.Id);
        enc.TryDecrypt("enc-crm-view").Returns(PermViewCrmId);
        enc.TryDecrypt("enc-leads-edit").Returns(PermEditLeadsId);
        roleRepo.GetByIdAsync(role.Id, Arg.Any<CancellationToken>()).Returns(role);
        guardian
            .ValidateRolePermissionChange(role.Id, Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<bool>>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.Arg<Func<CancellationToken, Task<Result<bool>>>>()(CancellationToken.None)
            );
        rolePermRepo
            .GetByRoleIdAsync(role.Id, Arg.Any<CancellationToken>())
            .Returns(new List<RolePermission>());
        tenantPermRepo
            .GetPermissionIdsForTenantAsync(TenantA, Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { PermViewCrmId, PermEditLeadsId });

        var handler = new AssignPermissionsToRoleCommandHandler(
            roleRepo,
            permRepo,
            rolePermRepo,
            tenantPermRepo,
            enc,
            uow,
            caller,
            roleAudit,
            guardian,
            permCache,
            cache,
            CreateLocalizer(),
            reqFields,
            auditService: secAudit
        );

        return (
            handler,
            roleRepo,
            permRepo,
            rolePermRepo,
            tenantPermRepo,
            uow,
            roleAudit,
            permCache,
            cache,
            secAudit,
            reqFields
        );
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("invalid-unparseable-id")]
    public async Task AssignPermissions_FailsClosedOnInvalidPermissionId_WithoutMutatingRole(
        string badId
    )
    {
        var role = new RoleEntity
        {
            Id = RoleId,
            TenantId = TenantA,
            Code = "MGR",
            NameEn = "Mgr",
            NameAr = "مدير",
        };
        var caller = FakeCurrentUser
            .SystemProtectedAdmin()
            .WithPermissions("roles.manage_permissions", "crm.view");
        var fx = CreateAssignFixture(role, caller);

        var result = await fx.Handler.Handle(
            new AssignPermissionsToRoleCommand(
                "enc-role",
                new[] { new PermissionAssignment(badId, null, null) }
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await fx
            .RoleRepo.DidNotReceive()
            .RemoveAllPermissionsDirectAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await fx
            .RoleRepo.DidNotReceive()
            .AddPermissionsDirectAsync(
                Arg.Any<IEnumerable<RolePermission>>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task AssignPermissions_FailsClosedOnMissingDbPermissionId_WithoutMutatingRole()
    {
        var role = new RoleEntity
        {
            Id = RoleId,
            TenantId = TenantA,
            Code = "MGR",
            NameEn = "Mgr",
            NameAr = "مدير",
        };
        var caller = FakeCurrentUser
            .SystemProtectedAdmin()
            .WithPermissions("roles.manage_permissions", "crm.view");
        var fx = CreateAssignFixture(role, caller);
        fx.PermRepo.GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<Permission>());

        var result = await fx.Handler.Handle(
            new AssignPermissionsToRoleCommand(
                "enc-role",
                new[] { new PermissionAssignment(PermViewCrmId.ToString(), null, null) }
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await fx
            .RoleRepo.DidNotReceive()
            .RemoveAllPermissionsDirectAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AssignPermissions_NormalizesRestrictedFields_TrimDeduplicateAndNullWhenEmpty()
    {
        var role = new RoleEntity
        {
            Id = RoleId,
            TenantId = TenantA,
            Code = "MGR",
            NameEn = "Mgr",
            NameAr = "مدير",
        };
        var caller = FakeCurrentUser
            .SystemProtectedAdmin()
            .WithPermissions("roles.manage_permissions", "crm.view", "leads.edit");
        var fx = CreateAssignFixture(role, caller);
        fx.PermRepo.GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new[] { CrmViewPermission(), LeadsEditPermission() });

        IReadOnlyList<RolePermission>? persisted = null;
        fx.RoleRepo.AddPermissionsDirectAsync(
                Arg.Do<IEnumerable<RolePermission>>(items => persisted = items.ToList()),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.CompletedTask);

        var result = await fx.Handler.Handle(
            new AssignPermissionsToRoleCommand(
                "enc-role",
                new[]
                {
                    new PermissionAssignment(
                        "enc-crm-view",
                        "  own_tenant ",
                        ["  salary ", "SALARY", " ", ""]
                    ),
                    new PermissionAssignment("enc-leads-edit", "   ", ["  ", ""]),
                }
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        persisted.Should().NotBeNull();
        persisted!.Should().HaveCount(2);

        var crmPerm = persisted!.Single(p => p.PermissionId == PermViewCrmId);
        crmPerm.ScopeOverride.Should().Be("own_tenant");
        crmPerm.RestrictedFieldsJson.Should().Be("[\"salary\"]");

        var leadsPerm = persisted.Single(p => p.PermissionId == PermEditLeadsId);
        leadsPerm.ScopeOverride.Should().BeNull();
        leadsPerm.RestrictedFieldsJson.Should().BeNull();
    }

    [Fact]
    public async Task AssignPermissions_WhenTransactionalInsertFails_DoesNotAuditOrInvalidateCaches()
    {
        var role = new RoleEntity
        {
            Id = RoleId,
            TenantId = TenantA,
            Code = "MGR",
            NameEn = "Mgr",
            NameAr = "مدير",
        };
        var caller = FakeCurrentUser
            .SystemProtectedAdmin()
            .WithPermissions("roles.manage_permissions", "crm.view");
        var fx = CreateAssignFixture(role, caller);
        fx.PermRepo.GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new[] { CrmViewPermission() });
        fx.RoleRepo.AddPermissionsDirectAsync(
                Arg.Any<IEnumerable<RolePermission>>(),
                Arg.Any<CancellationToken>()
            )
            .Throws(new InvalidOperationException("Simulated constraint failure"));

        Func<Task> act = () =>
            fx.Handler.Handle(
                new AssignPermissionsToRoleCommand(
                    "enc-role",
                    new[] { new PermissionAssignment("enc-crm-view", null, null) }
                ),
                CancellationToken.None
            );

        await act.Should().ThrowAsync<InvalidOperationException>();
        await fx
            .UnitOfWork.Received(1)
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<bool>>>>(),
                Arg.Any<CancellationToken>()
            );
        await fx
            .RoleAudit.DidNotReceive()
            .LogPermissionsChangeAsync(
                Arg.Any<RolePermissionsAuditEvent>(),
                Arg.Any<CancellationToken>()
            );
        fx.PermCache.DidNotReceive().InvalidateByRole(Arg.Any<Guid>());
        await fx
            .Cache.DidNotReceive()
            .RemoveByPrefixAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AssignPermissions_WhenOnlyScopeOrRestrictionsChange_EmitsModifiedAuditAndSecurityEvent()
    {
        var role = new RoleEntity
        {
            Id = RoleId,
            TenantId = TenantA,
            Code = "MGR",
            NameEn = "Mgr",
            NameAr = "مدير",
        };
        var caller = FakeCurrentUser
            .SystemProtectedAdmin()
            .WithPermissions("roles.manage_permissions", "crm.view");
        var fx = CreateAssignFixture(role, caller);
        fx.PermRepo.GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new[] { CrmViewPermission() });
        fx.RolePermRepo.GetByRoleIdAsync(RoleId, Arg.Any<CancellationToken>())
            .Returns(
                new List<RolePermission>
                {
                    new()
                    {
                        Id = Guid.NewGuid(),
                        RoleId = RoleId,
                        PermissionId = PermViewCrmId,
                        ScopeOverride = "own_tenant",
                        RestrictedFieldsJson = "[\"email\"]",
                        IsActive = true,
                    },
                }
            );

        RolePermissionsAuditEvent? capturedAudit = null;
        fx.RoleAudit.LogPermissionsChangeAsync(
                Arg.Do<RolePermissionsAuditEvent>(e => capturedAudit = e),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.CompletedTask);

        var res = await fx.Handler.Handle(
            new AssignPermissionsToRoleCommand(
                "enc-role",
                new[] { new PermissionAssignment("enc-crm-view", "own", ["email", "phone"]) }
            ),
            CancellationToken.None
        );

        res.IsSuccess.Should().BeTrue();
        capturedAudit.Should().NotBeNull();
        capturedAudit!.AddedPermissionIds.Should().BeEmpty();
        capturedAudit.RemovedPermissionIds.Should().BeEmpty();
        capturedAudit.ModifiedPermissionIds.Should().Equal(PermViewCrmId);

        await fx
            .SecurityAudit.Received(1)
            .LogSecurityEventAsync(
                "role.permissions_scope_or_fls_modified",
                Arg.Is<string?>(s => s != null && s.Contains("ModifiedPermissions=1")),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task CreateRole_WithoutInitialPermissions_DoesNotRequireOrInvokeSudo()
    {
        var command = new CreateRoleCommand(
            "Simple Role",
            "دور بسيط",
            "SIMPLE",
            null,
            null,
            "enc-tenant",
            10
        );
        command.HasInitialPermissions.Should().BeFalse();
        command.EnforceStrictStepUp.Should().BeFalse();

        var sudoService = Substitute.For<ISudoService>();
        var caller = FakeCurrentUser
            .SystemProtectedAdmin()
            .ForTenant(TenantA)
            .WithPermissions("roles.create");

        var securityEvaluator = Substitute.For<ISovereignAccountSecurityEvaluator>();
        securityEvaluator
            .EvaluateIpAllowlistAsync(
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((true, (string?)null));
        var behavior = new SovereignAccountSecurityBehavior<CreateRoleCommand, Result<string>>(
            caller,
            securityEvaluator,
            sudoService
        );

        var behaviorResult = await behavior.Handle(
            command,
            () => Task.FromResult(Result.Success("enc-new-role")),
            CancellationToken.None
        );

        behaviorResult.IsSuccess.Should().BeTrue();
        await sudoService
            .DidNotReceive()
            .ValidateCurrentSessionElevationAsync(
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            );

        var fx = CreateRoleHandlerFixture(caller, sudoService: sudoService);
        var handlerResult = await fx.Handler.Handle(command, CancellationToken.None);

        handlerResult.IsSuccess.Should().BeTrue();
        await sudoService
            .DidNotReceive()
            .ValidateCurrentSessionElevationAsync(
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task CreateRole_WithInitialPermissions_EnforcesStrictSudoAndBlocksCreationWithoutElevation()
    {
        var command = new CreateRoleCommand(
            "CRM Editor",
            "محرر",
            "CRM_EDITOR",
            null,
            null,
            "enc-tenant",
            10,
            null,
            false,
            new[] { "enc-crm-view" }
        );
        command.HasInitialPermissions.Should().BeTrue();
        command.EnforceStrictStepUp.Should().BeTrue();

        var sudoService = Substitute.For<ISudoService>();
        sudoService
            .ValidateCurrentSessionElevationAsync(
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new SudoValidationOutcome(
                    false,
                    "Identity.SudoRequired",
                    "Sudo step-up required.",
                    null,
                    null
                )
            );

        var caller = FakeCurrentUser
            .SystemProtectedAdmin()
            .ForTenant(TenantA)
            .WithPermissions("roles.create", "roles.manage_permissions", "crm.view");
        var fx = CreateRoleHandlerFixture(caller, sudoService: sudoService);

        var result = await fx.Handler.Handle(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Identity.SudoRequired");
        await fx
            .RoleRepo.DidNotReceive()
            .AddAsync(Arg.Any<RoleEntity>(), Arg.Any<CancellationToken>());
        await fx
            .RoleRepo.DidNotReceive()
            .AddPermissionsDirectAsync(
                Arg.Any<IEnumerable<RolePermission>>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task CreateRole_WithValidSudoAndInitialPermissions_ValidatesLandingPersistsAtomicallyAndAudits()
    {
        var sudoService = Substitute.For<ISudoService>();
        sudoService
            .ValidateCurrentSessionElevationAsync(
                Arg.Any<Guid>(),
                "valid-sudo",
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new SudoValidationOutcome(true, null, null, "totp", DateTime.UtcNow.AddMinutes(10))
            );

        var caller = FakeCurrentUser
            .SystemProtectedAdmin()
            .ForTenant(TenantA)
            .WithPermissions("roles.create", "roles.manage_permissions", "crm.view", "leads.edit");
        var fx = CreateRoleHandlerFixture(
            caller,
            sudoService: sudoService,
            workspaceRequiredPermission: "crm.view"
        );
        fx.PermRepo.GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new[] { CrmViewPermission(), LeadsEditPermission() });

        RoleEntity? createdRole = null;
        IReadOnlyList<RolePermission>? createdRolePerms = null;
        await fx.RoleRepo.AddAsync(
            Arg.Do<RoleEntity>(r => createdRole = r),
            Arg.Any<CancellationToken>()
        );
        fx.RoleRepo.AddPermissionsDirectAsync(
                Arg.Do<IEnumerable<RolePermission>>(items => createdRolePerms = items.ToList()),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.CompletedTask);

        var command = new CreateRoleCommand(
            "CRM Lead",
            "قائد المبيعات",
            "CRM_LEAD",
            null,
            null,
            "enc-tenant",
            10,
            "workspace:crm",
            true,
            new[] { "enc-crm-view" },
            new[]
            {
                new PermissionAssignment("enc-leads-edit", "own_tenant", ["  ssn ", "SSN", ""]),
            }
        )
        {
            StepUpToken = "valid-sudo",
        };

        var result = await fx.Handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        createdRole.Should().NotBeNull();
        createdRole!.DefaultLandingTarget.Should().Be("workspace:crm");
        createdRolePerms.Should().NotBeNull();
        createdRolePerms!.Should().HaveCount(2);
        createdRolePerms.Should().OnlyContain(rp => rp.RoleId == createdRole.Id);
        createdRolePerms!
            .Single(rp => rp.PermissionId == PermEditLeadsId)
            .RestrictedFieldsJson.Should()
            .Be("[\"ssn\"]");

        fx.PermCache.Received(1).InvalidateByRole(createdRole.Id);
        await fx
            .Cache.Received(1)
            .RemoveByPrefixAsync($"t={TenantA:N}:Roles:", Arg.Any<CancellationToken>());
        await fx
            .Cache.Received(1)
            .RemoveByPrefixAsync($"t={TenantA:N}:Permissions:", Arg.Any<CancellationToken>());
        await fx.NavStamp.Received(1).BumpTenantAsync(TenantA, Arg.Any<CancellationToken>());
        await fx
            .RoleAudit.Received(1)
            .LogPermissionsChangeAsync(
                Arg.Is<RolePermissionsAuditEvent>(e =>
                    e.RoleId == createdRole.Id && e.AddedPermissionIds.Count == 2
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task CreateRole_WithEscalatedPlatformOrRequiredFieldRestrictedPermission_FailsBeforeCreatingRole()
    {
        var sudoService = Substitute.For<ISudoService>();
        sudoService
            .ValidateCurrentSessionElevationAsync(
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new SudoValidationOutcome(true, null, null, "totp", DateTime.UtcNow.AddMinutes(10))
            );

        var caller = FakeCurrentUser
            .SystemProtectedAdmin()
            .ForTenant(TenantA)
            .WithPermissions("roles.create", "roles.manage_permissions", "crm.view");
        var fx = CreateRoleHandlerFixture(caller, sudoService: sudoService);
        fx.PermRepo.GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new[] { CrmViewPermission(platformOnly: true) });

        var platformRes = await fx.Handler.Handle(
            new CreateRoleCommand(
                "Bad Role",
                "دور",
                "BAD",
                null,
                null,
                "enc-tenant",
                10,
                null,
                false,
                new[] { "enc-crm-view" }
            ),
            CancellationToken.None
        );

        platformRes.IsFailure.Should().BeTrue();
        platformRes.Error.Code.Should().Be(ErrorCodes.PermissionEscalation);

        fx.PermRepo.GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new[] { CrmViewPermission(platformOnly: false) });
        fx.RequiredFields.GetRequiredFieldKeysAsync("crm", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "leadName" });

        var r6Res = await fx.Handler.Handle(
            new CreateRoleCommand(
                "Bad R6 Role",
                "دور",
                "BAD_R6",
                null,
                null,
                "enc-tenant",
                10,
                null,
                false,
                null,
                new[] { new PermissionAssignment("enc-crm-view", null, ["leadName"]) }
            ),
            CancellationToken.None
        );

        r6Res.IsFailure.Should().BeTrue();
        r6Res.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await fx
            .RoleRepo.DidNotReceive()
            .AddAsync(Arg.Any<RoleEntity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateRole_WithInitialPermissions_WithoutManagePermissions_FailsForbiddenBeforeCreatingRole()
    {
        var sudoService = Substitute.For<ISudoService>();
        sudoService
            .ValidateCurrentSessionElevationAsync(
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new SudoValidationOutcome(true, null, null, "totp", DateTime.UtcNow.AddMinutes(10))
            );

        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("roles.create", "crm.view");

        var adminRepo = Substitute.For<IAdminRepository>();
        var delegatedAdmin = new Identity.Domain.Entities.Admin
        {
            Id = caller.Id!.Value,
            TenantId = TenantA,
            Username = "delegated",
            Email = "delegated@example.test",
        };
        delegatedAdmin.AdminRoles.Add(
            new AdminRole
            {
                Id = Guid.NewGuid(),
                AdminId = caller.Id!.Value,
                IsActive = true,
                Role = new RoleEntity
                {
                    Id = Guid.NewGuid(),
                    TenantId = TenantA,
                    Priority = 5,
                    IsActive = true,
                },
            }
        );
        adminRepo
            .GetWithRolesAsync(caller.Id!.Value, Arg.Any<CancellationToken>())
            .Returns(delegatedAdmin);

        var fx = CreateRoleHandlerFixture(
            caller,
            sudoService: sudoService,
            adminRepository: adminRepo
        );

        var command = new CreateRoleCommand(
            "Delegated Escalation",
            "تصعيد",
            "DELEGATED_ESC",
            null,
            null,
            "enc-tenant",
            10,
            null,
            false,
            new[] { "enc-crm-view" }
        )
        {
            StepUpToken = "valid-sudo",
        };

        var result = await fx.Handler.Handle(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await sudoService
            .DidNotReceiveWithAnyArgs()
            .ValidateCurrentSessionElevationAsync(default, default, default);
        await fx
            .PermRepo.DidNotReceive()
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>());
        await fx
            .RoleRepo.DidNotReceive()
            .AddAsync(Arg.Any<RoleEntity>(), Arg.Any<CancellationToken>());
        await fx
            .RoleRepo.DidNotReceive()
            .AddPermissionsDirectAsync(
                Arg.Any<IEnumerable<RolePermission>>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task CreateRole_WithInitialPermissions_WhenSudoServiceUnavailable_FailsClosed()
    {
        var caller = FakeCurrentUser
            .SystemProtectedAdmin()
            .ForTenant(TenantA)
            .WithPermissions("roles.create", "roles.manage_permissions", "crm.view");
        var fx = CreateRoleHandlerFixture(caller, sudoService: null);

        var command = new CreateRoleCommand(
            "No Sudo Role",
            "دور",
            "NO_SUDO_ROLE",
            null,
            null,
            "enc-tenant",
            10,
            null,
            false,
            new[] { "enc-crm-view" }
        );

        var result = await fx.Handler.Handle(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.InternalError);
        await fx
            .PermRepo.DidNotReceive()
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>());
        await fx
            .RoleRepo.DidNotReceive()
            .AddAsync(Arg.Any<RoleEntity>(), Arg.Any<CancellationToken>());
        await fx
            .RoleRepo.DidNotReceive()
            .AddPermissionsDirectAsync(
                Arg.Any<IEnumerable<RolePermission>>(),
                Arg.Any<CancellationToken>()
            );
    }

    private static (
        CreateRoleCommandHandler Handler,
        IRoleRepository RoleRepo,
        IPermissionRepository PermRepo,
        ITenantPermissionRepository TenantPermRepo,
        ICustomFieldRequiredFieldsQuery RequiredFields,
        IRoleAuditService RoleAudit,
        IAdminPermissionCache PermCache,
        ICacheService Cache,
        INavigationCacheStampService NavStamp
    ) CreateRoleHandlerFixture(
        ICurrentUser caller,
        ISudoService? sudoService = null,
        string? workspaceRequiredPermission = null,
        IAdminRepository? adminRepository = null
    )
    {
        var roleRepo = Substitute.For<IRoleRepository>();
        var adminRepo = adminRepository ?? Substitute.For<IAdminRepository>();
        var tenantRepo = Substitute.For<ITenantRepository>();
        var enc = Substitute.For<IIdEncryptionService>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var quota = Substitute.For<ITenantQuotaService>();
        var dataScope = Substitute.For<IDataScopeService>();
        var permRepo = Substitute.For<IPermissionRepository>();
        var tenantPermRepo = Substitute.For<ITenantPermissionRepository>();
        var requiredFields = Substitute.For<ICustomFieldRequiredFieldsQuery>();
        var roleAudit = Substitute.For<IRoleAuditService>();
        var permCache = Substitute.For<IAdminPermissionCache>();
        var cache = Substitute.For<ICacheService>();
        var navStamp = Substitute.For<INavigationCacheStampService>();
        var menuRepo = Substitute.For<IMenuItemRepository>();
        var wsRepo = Substitute.For<IWorkspaceRepository>();

        enc.TryDecrypt("enc-tenant").Returns(TenantA);
        enc.TryDecrypt("enc-crm-view").Returns(PermViewCrmId);
        enc.TryDecrypt("enc-leads-edit").Returns(PermEditLeadsId);
        enc.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");

        tenantRepo
            .GetByIdAsync(TenantA, Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = TenantA,
                    Code = "TA",
                    Name = "Tenant A",
                }
            );
        quota.CanCreateRoleAsync(TenantA, Arg.Any<CancellationToken>()).Returns(Result.Success());
        dataScope
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns([TenantA]);
        uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<string>>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.Arg<Func<CancellationToken, Task<Result<string>>>>()(CancellationToken.None)
            );
        tenantPermRepo
            .GetPermissionIdsForTenantAsync(TenantA, Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { PermViewCrmId, PermEditLeadsId });
        wsRepo
            .GetByKeyAsync("crm", Arg.Any<CancellationToken>())
            .Returns(
                new Workspace
                {
                    Id = Guid.NewGuid(),
                    Key = "crm",
                    NameEn = "CRM",
                    NameAr = "CRM",
                    IsEnabled = true,
                    ContextScope = WorkspaceContextScope.TenantOnly,
                    RequiredPermission = workspaceRequiredPermission,
                }
            );

        var landingValidator = new LandingTargetValidator(menuRepo, wsRepo, CreateLocalizer());
        var handler = new CreateRoleCommandHandler(
            roleRepo,
            adminRepo,
            tenantRepo,
            enc,
            uow,
            quota,
            dataScope,
            caller,
            CreateLocalizer(),
            landingValidator,
            permRepo,
            tenantPermRepo,
            requiredFields,
            roleAudit,
            permCache,
            cache,
            navStamp,
            sudoService
        );

        return (
            handler,
            roleRepo,
            permRepo,
            tenantPermRepo,
            requiredFields,
            roleAudit,
            permCache,
            cache,
            navStamp
        );
    }
}
