using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Settings;
using Identity.Application.Abstractions;
using Identity.Application.Commands.User;
using Identity.Application.Commands.TenantDomain;
using Identity.Application.Queries.TenantDomain;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Options;
using NSubstitute;
using TestCommon.Authorization;

namespace AuthorizationGates.Tests;

/// <summary>
/// Refusal coverage for the five Identity handlers touched by this morning's null-tenant
/// ownership-guard fix that are NOT already covered by <see cref="OrganizationCoreOwnershipRefusalTests"/>
/// or <see cref="IdentityAuthorizationRefusalTests"/>: <see cref="SyncAdminRolesCommandHandler"/>,
/// <see cref="AddTenantDomainCommandHandler"/>, <see cref="RemoveRoleFromAdminCommandHandler"/>,
/// <see cref="TransferProtectionCommandHandler"/> and <see cref="GetTenantDomainsQueryHandler"/>.
///
/// <para>
/// <b>What changed and why it needs a test.</b> Every one of these five handlers used to read
/// <c>if (_currentUser.TenantId.HasValue &amp;&amp; row.TenantId != _currentUser.TenantId) return
/// &lt;refusal&gt;;</c> immediately after loading the row it is about to read or mutate -- a caller
/// with no tenant claim at all skipped the check entirely and reached the row regardless of whose
/// it was. The fix splits the null-tenant case into its own branch that refuses unless the caller
/// is <c>IsSystemProtectedAdmin</c> (confirmed by reading each handler; none of the five reads
/// <c>IsSuperAdmin</c> for this particular gate). That branch is new, untested code.
/// </para>
///
/// <para>
/// <b>Two shapes, split by what the scanner in <see cref="AuthorizationRefusalCoverageTests"/> can
/// see.</b> <see cref="SyncAdminRolesCommandHandler"/> and <see cref="AddTenantDomainCommandHandler"/>
/// each also call <c>Error.Forbidden</c> somewhere else in the same type (the SYSTEM_SUPER_ADMIN
/// exclusivity check, and the custom-domains feature gate, respectively) -- so the scanner marks
/// the whole TYPE as <c>ProducesRefusal</c> and counts it on the Forbidden-surface, which needs an
/// <see cref="AuthorizationRefusalAttribute"/>-decorated test even though the specific refusal this
/// file exercises returns <c>NotFound</c>. <see cref="RemoveRoleFromAdminCommandHandler"/>,
/// <see cref="TransferProtectionCommandHandler"/> and <see cref="GetTenantDomainsQueryHandler"/>
/// never call <c>Error.Forbidden</c> anywhere, so the scanner classifies them scope-only -- same
/// bucket as <c>UpdateFieldVisibilityRuleCommandHandler</c> in the coverage gate's own
/// <c>ScopeOnlyDecisions</c> inventory, and the same reasoning: a real refusal (<c>NotFound</c>, not
/// <c>Forbidden</c>) that the scanner's <c>ProducesRefusal</c> flag cannot see, because a
/// <c>Forbidden</c> response here would confirm a cross-tenant row exists. Those three get a plain
/// <c>[Fact]</c> with no attribute, following <c>FieldVisibilityRuleCrudTests</c>'s
/// <c>Update_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperAdmin</c> shape.
/// </para>
///
/// <para>
/// <b>Every refusal test is paired with a positive control</b> that flips only
/// <c>IsSystemProtectedAdmin</c> and asserts the SAME refusal does NOT fire. None of the five needs
/// to reach full success to prove the gate was passed -- <see cref="SyncAdminRolesCommandHandler"/>
/// and <see cref="GetTenantDomainsQueryHandler"/> happen to reach it anyway (an empty role-sync and
/// an empty domain list are both legitimately successful); the other three are asserted by the
/// DIFFERENT, distinguishable refusal message each lands on next, which is what proves the
/// ownership gate was actually passed rather than never reached (the "reach past the gate" pattern
/// <c>BookingAuthorizationRefusalTests</c> already uses).
/// </para>
///
/// <para>
/// Mutation-tested: for each handler, the null-tenant <c>else if (!_currentUser.IsSystemProtectedAdmin)</c>
/// branch was temporarily commented out, the corresponding refusal test was confirmed to go RED,
/// and the handler was restored and confirmed GREEN again.
/// </para>
/// </summary>
public sealed class IdentityAdminAndTenantDomainOwnershipRefusalTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    private readonly PassthroughLocalizer _l = new();
    private readonly FakeIdEncryptionService _enc = new();

    // ── SyncAdminRolesCommandHandler ─────────────────────────────────────────────
    //
    // Forbidden-surface: the type also refuses SYSTEM_SUPER_ADMIN role assignment with
    // Error.Forbidden, so the scanner counts the whole type on RefusalSurface().

    [Fact]
    [AuthorizationRefusal(
        typeof(SyncUserRolesCommandHandler),
        "a null-tenant caller may load and nuke-and-pave another admin's roles unless the caller is the system protected admin"
    )]
    public async Task SyncAdminRoles_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSystemProtected()
    {
        var adminId = Guid.NewGuid();
        var target = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            Username = "target",
            Email = "target@example.test",
            TenantId = TenantA,
        };
        var caller = FakeCurrentUser.Authenticated();

        var result = await BuildSyncAdminRolesHandler(caller, target)
            .Handle(new SyncUserRolesCommand(adminId.ToString(), []), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        // Pinning the message, not just the code: SyncAdminRolesCommandHandler returns
        // ErrorCodes.NotFound from several different NotFound branches (bad ScopeTenantId, bad
        // AdminId, missing admin, missing role), so only the exact "admin not found" message
        // says THIS is the ownership branch and not one of the others firing for an unrelated
        // reason.
        result.Error!.Message.Should().Be("admin not found");
    }

    [Fact]
    public async Task SyncAdminRoles_ShouldReachPastTheGate_WhenCallerIsSystemProtected()
    {
        var adminId = Guid.NewGuid();
        var target = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            Username = "target",
            Email = "target@example.test",
            TenantId = TenantA,
        };
        var caller = FakeCurrentUser.SystemProtectedAdmin();

        var result = await BuildSyncAdminRolesHandler(caller, target)
            .Handle(new SyncUserRolesCommand(adminId.ToString(), []), CancellationToken.None);

        // An empty assignment list against an admin with no existing roles is a legitimately
        // successful no-op sync, so this reaches all the way through rather than needing a
        // second distinguishable refusal.
        result.IsSuccess.Should().BeTrue();
    }

    private SyncUserRolesCommandHandler BuildSyncAdminRolesHandler(
        ICurrentUser caller,
        global::Identity.Domain.Entities.User target
    )
    {
        var adminRepository = Substitute.For<IUserRepository>();
        adminRepository.GetWithRolesAsync(target.Id, Arg.Any<CancellationToken>()).Returns(target);
        adminRepository
            .RemoveRolesByScopeAsync(target.Id, Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(0);

        var roleRepository = Substitute.For<IRoleRepository>();
        roleRepository
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<Role>());

        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<bool>>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(call =>
                call.Arg<Func<CancellationToken, Task<Result<bool>>>>()
                    .Invoke(CancellationToken.None)
            );

        var guardianService = Substitute.For<ITenantGuardianService>();
        guardianService
            .RecalculateLastSuperAdminFlags(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var auditService = Substitute.For<IRoleAuditService>();
        auditService
            .LogAdminRolesSyncAsync(
                Arg.Any<Identity.Domain.Events.AdminRolesSyncAuditEvent>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.CompletedTask);

        return new SyncUserRolesCommandHandler(
            adminRepository,
            roleRepository,
            _enc,
            caller,
            Substitute.For<IDataScopeService>(),
            unitOfWork,
            auditService,
            guardianService,
            Substitute.For<IAdminPermissionCache>(),
            _l
        );
    }

    // ── AddTenantDomainCommandHandler ────────────────────────────────────────────
    //
    // Forbidden-surface: the type also refuses with Error.Forbidden when the
    // Tenancy.CustomDomain.Enabled feature is off, so the scanner counts the whole type on
    // RefusalSurface().

    [Fact]
    [AuthorizationRefusal(
        typeof(AddTenantDomainCommandHandler),
        "a null-tenant caller may add a custom domain to another tenant unless the caller is the system protected admin"
    )]
    public async Task AddTenantDomain_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSystemProtected()
    {
        var tenantId = Guid.NewGuid();
        var caller = FakeCurrentUser.Authenticated();

        var result = await BuildAddTenantDomainHandler(caller, new Tenant { Id = tenantId })
            .Handle(
                new AddTenantDomainCommand(tenantId.ToString(), "example.com"),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error!.Message.Should().Be("tenant not found");
        result.Error!.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task AddTenantDomain_ShouldReachPastTheGate_WhenCallerIsSystemProtected()
    {
        var tenantId = Guid.NewGuid();
        var caller = FakeCurrentUser.SystemProtectedAdmin();

        var result = await BuildAddTenantDomainHandler(caller, new Tenant { Id = tenantId })
            .Handle(
                new AddTenantDomainCommand(tenantId.ToString(), "example.com"),
                CancellationToken.None
            );

        // Past the ownership gate the tenant is found (not deleted), and the feature checker
        // substitute is left unconfigured (defaults to false), so the handler refuses at the
        // NEXT gate -- the custom-domains feature check -- instead. A DIFFERENT refusal than
        // "tenant not found" proves the ownership check was actually passed.
        result.Error!.Message.Should().Be("domain.customDomainsNotEnabled");
        result.Error!.Code.Should().Be(ErrorCodes.Forbidden);
    }

    private AddTenantDomainCommandHandler BuildAddTenantDomainHandler(
        ICurrentUser caller,
        Tenant tenant
    )
    {
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.GetByIdAsync(tenant.Id, Arg.Any<CancellationToken>()).Returns(tenant);

        return new AddTenantDomainCommandHandler(
            tenantRepo,
            Substitute.For<ITenantDomainRepository>(),
            Substitute.For<IIdentityUnitOfWork>(),
            _enc,
            Substitute.For<IFeatureChecker>(),
            caller,
            _l,
            Options.Create(new TenancySettings())
        );
    }

    // ── RemoveRoleFromAdminCommandHandler ────────────────────────────────────────
    //
    // Scope-only surface: no Error.Forbidden anywhere in the type. Both refusals it produces --
    // this one and the missing-role-assignment one below -- are NotFound, on purpose (a Forbidden
    // here would confirm the row exists), so this gets the plain-[Fact], no-attribute template.

    [Fact]
    public async Task RemoveRoleFromAdmin_ShouldReturnNotFound_WhenCallerHasNoTenantClaimAndIsNotSystemProtected()
    {
        var adminId = Guid.NewGuid();
        var roleId = Guid.NewGuid();
        var target = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            Username = "target",
            Email = "target@example.test",
            TenantId = TenantA,
        };
        var caller = FakeCurrentUser.Authenticated();
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();

        var handler = BuildRemoveRoleFromAdminHandler(caller, target, unitOfWork);

        var result = await handler.Handle(
            new RemoveRoleFromUserCommand(adminId.ToString(), roleId.ToString(), null),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.NotFound);
        result.Error!.Message.Should().Be("admin not found");
        // Nothing was written -- the refusal precedes every effect.
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RemoveRoleFromAdmin_ShouldReachPastTheGate_WhenCallerIsSystemProtected()
    {
        var adminId = Guid.NewGuid();
        var roleId = Guid.NewGuid();
        var target = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            Username = "target",
            Email = "target@example.test",
            TenantId = TenantA,
        };
        var caller = FakeCurrentUser.SystemProtectedAdmin();

        var handler = BuildRemoveRoleFromAdminHandler(
            caller,
            target,
            Substitute.For<IIdentityUnitOfWork>()
        );

        var result = await handler.Handle(
            new RemoveRoleFromUserCommand(adminId.ToString(), roleId.ToString(), null),
            CancellationToken.None
        );

        // Past the ownership gate the target admin genuinely has no matching role assignment
        // (AdminRoles defaults empty), so the handler refuses at the NEXT gate instead -- a
        // DIFFERENT NotFound message that proves the ownership check was actually passed.
        result.Error!.Message.Should().Be("roleAssignment not found");
    }

    [Fact]
    public async Task RemoveRoleFromAdmin_ShouldDenyAssignmentOutsidePermissionScope()
    {
        var adminId = Guid.NewGuid();
        var roleId = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var target = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            Username = "shared-target",
            Email = "shared@example.test",
            TenantId = TenantA,
            AdminRoles = [new UserRole { RoleId = roleId, TenantId = tenantB }],
        };
        var caller = FakeCurrentUser.Authenticated().WithId(Guid.NewGuid()).ForTenant(TenantA);
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("admins.assign_roles", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>([TenantA]));

        var handler = BuildRemoveRoleFromAdminHandler(caller, target, unitOfWork, dataScope);
        var result = await handler.Handle(
            new RemoveRoleFromUserCommand(
                adminId.ToString(),
                roleId.ToString(),
                tenantB.ToString()
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error!.Message.Should().Be("roleAssignment not found");
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private RemoveRoleFromUserCommandHandler BuildRemoveRoleFromAdminHandler(
        ICurrentUser caller,
        global::Identity.Domain.Entities.User target,
        IIdentityUnitOfWork unitOfWork,
        IDataScopeService? dataScopeService = null
    )
    {
        var adminRepository = Substitute.For<IUserRepository>();
        adminRepository.GetWithRolesAsync(target.Id, Arg.Any<CancellationToken>()).Returns(target);

        return new RemoveRoleFromUserCommandHandler(
            adminRepository,
            Substitute.For<IRoleRepository>(),
            _enc,
            caller,
            dataScopeService ?? Substitute.For<IDataScopeService>(),
            unitOfWork,
            Substitute.For<IRoleAuditService>(),
            Substitute.For<IAdminPermissionCache>(),
            _l
        );
    }

    // ── TransferProtectionCommandHandler ─────────────────────────────────────────
    //
    // Scope-only surface: no Error.Forbidden anywhere in the type.

    [Fact]
    public async Task TransferProtection_ShouldReturnNotFound_WhenCallerHasNoTenantClaimAndIsNotSystemProtected()
    {
        var toAdminId = Guid.NewGuid();
        var toAdmin = new global::Identity.Domain.Entities.User
        {
            Id = toAdminId,
            Username = "target",
            Email = "target@example.test",
            TenantId = TenantA,
        };
        var caller = FakeCurrentUser.Authenticated();
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();

        var handler = BuildTransferProtectionHandler(caller, toAdmin, unitOfWork);

        var result = await handler.Handle(
            new TransferProtectionCommand(toAdminId.ToString()),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.NotFound);
        result.Error!.Message.Should().Be("admin not found");
        await unitOfWork
            .DidNotReceive()
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result>>>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task TransferProtection_ShouldReachPastTheGate_WhenCallerIsSystemProtected()
    {
        var toAdminId = Guid.NewGuid();
        var toAdmin = new global::Identity.Domain.Entities.User
        {
            Id = toAdminId,
            Username = "target",
            Email = "target@example.test",
            TenantId = TenantA,
        };
        var caller = FakeCurrentUser.SystemProtectedAdmin();

        var handler = BuildTransferProtectionHandler(
            caller,
            toAdmin,
            Substitute.For<IIdentityUnitOfWork>()
        );

        var result = await handler.Handle(
            new TransferProtectionCommand(toAdminId.ToString()),
            CancellationToken.None
        );

        // Past the ownership gate the handler looks for the tenant's currently-protected admin.
        // The repository substitute is left unconfigured for GetProtectedAdminAsync (returns
        // null), so the handler refuses at the NEXT gate instead -- a DIFFERENT message
        // ("admin.noProtectedAdminFound" is a literal localization key, not an entity-not-found
        // template, so it can never collide with "admin not found") that proves the ownership
        // check was actually passed.
        result.Error!.Message.Should().Be("admin.noProtectedAdminFound");
    }

    private TransferProtectionCommandHandler BuildTransferProtectionHandler(
        ICurrentUser caller,
        global::Identity.Domain.Entities.User toAdmin,
        IIdentityUnitOfWork unitOfWork
    )
    {
        var adminRepository = Substitute.For<IUserRepository>();
        adminRepository
            .GetByIdIgnoreFiltersAsync(toAdmin.Id, Arg.Any<CancellationToken>())
            .Returns(toAdmin);

        return new TransferProtectionCommandHandler(
            adminRepository,
            Substitute.For<IRoleRepository>(),
            Substitute.For<ITenantGuardianService>(),
            _enc,
            unitOfWork,
            caller,
            Substitute.For<IAdminPermissionCache>(),
            _l
        );
    }

    // ── GetTenantDomainsQueryHandler ─────────────────────────────────────────────
    //
    // Scope-only surface: no Error.Forbidden anywhere in the type. This handler's OWN module
    // fixture (tests/Identity.Application.Tests/GetTenantDomainsQueryHandlerTests.cs) was already
    // repaired for the platform-caller case, but that coverage cannot be counted by the
    // completeness gate -- AuthorizationRefusalCoverageTests only scans this assembly (the one
    // whose references reach every module's handlers at once) -- so this is a separate, dedicated
    // test proving the same refusal, here.

    [Fact]
    public async Task GetTenantDomains_ShouldReturnNotFound_WhenCallerHasNoTenantClaimAndIsNotSystemProtected()
    {
        var tenantId = Guid.NewGuid();
        var domainRepo = Substitute.For<ITenantDomainRepository>();
        var caller = FakeCurrentUser.Authenticated();

        var handler = new GetTenantDomainsQueryHandler(
            domainRepo,
            _enc,
            _l,
            caller,
            Options.Create(new TenancySettings())
        );

        var result = await handler.Handle(
            new GetTenantDomainsQuery(tenantId.ToString()),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.NotFound);
        result.Error!.Code.Should().Be(ErrorCodes.NotFound);
        await domainRepo
            .DidNotReceive()
            .GetByTenantIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetTenantDomains_ShouldSucceed_WhenCallerIsSystemProtected()
    {
        var tenantId = Guid.NewGuid();
        var domainRepo = Substitute.For<ITenantDomainRepository>();
        domainRepo
            .GetByTenantIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(new List<TenantDomain>());
        var caller = FakeCurrentUser.SystemProtectedAdmin();

        var handler = new GetTenantDomainsQueryHandler(
            domainRepo,
            _enc,
            _l,
            caller,
            Options.Create(new TenancySettings())
        );

        var result = await handler.Handle(
            new GetTenantDomainsQuery(tenantId.ToString()),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await domainRepo.Received(1).GetByTenantIdAsync(tenantId, Arg.Any<CancellationToken>());
    }
}
