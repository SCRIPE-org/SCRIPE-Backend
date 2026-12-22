using System.Text.Json;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Personnel;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Core.Infrastructure.Database;
using Identity.Application.Abstractions;
using Identity.Application.Commands.IdentityContext;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Identity.Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Identity.Application.Tests.Services;

/// <summary>
/// Security contract for fail-closed <see cref="OperationalScopeTargetKind.Branch"/> operational
/// scope evaluation, cross-tenant horizontal privilege boundaries, audit payload validity, home
/// branch fallback verification, and caller ceiling enforcement on grant creation.
/// </summary>
public sealed class OperationalScopeBranchTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _foreignTenantId = Guid.NewGuid();
    private readonly Guid _adminId = Guid.NewGuid();
    private readonly Guid _peerId = Guid.NewGuid();
    private readonly Guid _branchA = Guid.NewGuid();
    private readonly Guid _branchB = Guid.NewGuid();

    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ITenantRepository _tenants = Substitute.For<ITenantRepository>();
    private readonly IUserRepository _admins = Substitute.For<IUserRepository>();
    private readonly IOperationalScopeGrantRepository _grants =
        Substitute.For<IOperationalScopeGrantRepository>();
    private readonly IAuditService _audit = Substitute.For<IAuditService>();
    private readonly IStaffReader _staffReader = Substitute.For<IStaffReader>();
    private readonly IOperationalScopeTargetOwnershipVerifier _branchVerifier =
        Substitute.For<IOperationalScopeTargetOwnershipVerifier>();

    public OperationalScopeBranchTests()
    {
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.IsAdmin.Returns(true);
        _currentUser.IsSystemProtectedAdmin.Returns(false);
        _currentUser.IsSuperAdmin.Returns(false);
        _currentUser.IsMembershipContext.Returns(false);
        _currentUser.Id.Returns(_adminId);
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.CanAccessTenant(_tenantId).Returns(true);

        _tenants
            .GetByIdAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns(CreateTenant(_tenantId, VenueOperatorScopeMode.Restricted));
        _admins
            .GetProtectedAdminAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns((global::Identity.Domain.Entities.User?)null);
        _grants
            .GetActiveForAdminAndTenantAsync(_adminId, _tenantId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<OperationalScopeGrant>());
        _staffReader
            .GetAssignedOrganizationUnitIdsForUserAsync(
                _tenantId,
                _adminId,
                Arg.Any<CancellationToken>()
            )
            .Returns(Array.Empty<Guid>());
    }

    [Fact]
    public async Task CanAccessBranchAsync_NonAdminSuperUser_DeniesBeforeTenantLookup()
    {
        _currentUser.IsAdmin.Returns(false);
        _currentUser.IsSuperAdmin.Returns(true);
        _currentUser.IsSystemProtectedAdmin.Returns(true);
        var resolver = CreateResolver();

        var allowed = await resolver.CanAccessBranchAsync(_tenantId, _branchA);
        var batch = await resolver.GetAccessibleBranchIdsAsync(_tenantId, [_branchA, _branchB]);

        allowed.Should().BeFalse();
        batch.Should().BeEmpty();
        await _tenants.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default);
    }

    [Fact]
    public async Task CanAccessBranchAsync_TenantScopedSuperAdminWithoutSystemProtection_DeniedCrossTenant()
    {
        _currentUser.IsSuperAdmin.Returns(true);
        _currentUser.IsSystemProtectedAdmin.Returns(false);
        _currentUser.CanAccessTenant(_foreignTenantId).Returns(false);
        _tenants
            .GetByIdAsync(_foreignTenantId, Arg.Any<CancellationToken>())
            .Returns(CreateTenant(_foreignTenantId, VenueOperatorScopeMode.TenantWide));
        var resolver = CreateResolver();

        var allowed = await resolver.CanAccessBranchAsync(_foreignTenantId, _branchA);
        var batch = await resolver.GetAccessibleBranchIdsAsync(_foreignTenantId, [_branchA]);

        allowed.Should().BeFalse();
        batch.Should().BeEmpty();
        await _tenants.DidNotReceive().GetByIdAsync(_foreignTenantId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CanAccessBranchAsync_SystemProtectedPlatformAdmin_AllowsUnconditionallyAndDeduplicatesBatch()
    {
        _currentUser.IsSystemProtectedAdmin.Returns(true);
        _currentUser.CanAccessTenant(_foreignTenantId).Returns(false);
        var resolver = CreateResolver();

        var allowed = await resolver.CanAccessBranchAsync(_foreignTenantId, _branchA);
        var batch = await resolver.GetAccessibleBranchIdsAsync(
            _foreignTenantId,
            [_branchA, Guid.Empty, _branchA, _branchB]
        );

        allowed.Should().BeTrue();
        batch.Should().BeEquivalentTo([_branchA, _branchB]);
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    public async Task CanAccessBranchAsync_InactiveDeletedOrSuspendedTenant_DeniesFailClosed(
        bool isActive,
        bool isDeleted,
        bool isSuspended
    )
    {
        var tenant = CreateTenant(_tenantId, VenueOperatorScopeMode.TenantWide);
        tenant.IsActive = isActive;
        tenant.IsDeleted = isDeleted;
        tenant.IsSuspended = isSuspended;
        _tenants.GetByIdAsync(_tenantId, Arg.Any<CancellationToken>()).Returns(tenant);
        _grants
            .GetActiveForAdminAndTenantAsync(_adminId, _tenantId, Arg.Any<CancellationToken>())
            .Returns([CreateBranchGrant(_branchA)]);
        var resolver = CreateResolver();

        var allowed = await resolver.CanAccessBranchAsync(_tenantId, _branchA);

        allowed.Should().BeFalse();
    }

    [Fact]
    public async Task CanAccessBranchAsync_VenueTenantWideModeIgnored_DeniesWithZeroBranchGrants()
    {
        _tenants
            .GetByIdAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns(CreateTenant(_tenantId, VenueOperatorScopeMode.TenantWide));
        var resolver = CreateResolver();

        var allowed = await resolver.CanAccessBranchAsync(_tenantId, _branchA);
        var batch = await resolver.GetAccessibleBranchIdsAsync(_tenantId, [_branchA, _branchB]);

        allowed.Should().BeFalse();
        batch.Should().BeEmpty();
    }

    [Fact]
    public async Task CanAccessBranchAsync_ProtectedTenantOwner_AllowedOnlyOutsideMembershipContext()
    {
        _admins
            .GetProtectedAdminAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns(new global::Identity.Domain.Entities.User { Id = _adminId, TenantId = _tenantId });
        var resolver = CreateResolver();

        _currentUser.IsMembershipContext.Returns(false);
        var directAccess = await resolver.CanAccessBranchAsync(_tenantId, _branchA);

        _currentUser.IsMembershipContext.Returns(true);
        var membershipAccess = await resolver.CanAccessBranchAsync(_tenantId, _branchA);

        directAccess.Should().BeTrue();
        membershipAccess.Should().BeFalse();
    }

    [Fact]
    public async Task CanAccessBranchAsync_RejectsVenueOverride_AndAuditsValidJsonForBranchOverride()
    {
        _currentUser.HasPermissionForTenant("venue.scope.override", _tenantId).Returns(true);
        _currentUser.HasPermissionForTenant("branches.scope-override", _tenantId).Returns(false);
        var resolver = CreateResolver();

        var rejectedVenueOverride = await resolver.CanAccessBranchAsync(
            _tenantId,
            _branchA,
            overridePermission: "venue.scope.override"
        );
        rejectedVenueOverride.Should().BeFalse();

        const string customOverride = "academy.branches.\"scope-override\"";
        _currentUser.HasPermissionForTenant(customOverride, _tenantId).Returns(true);

        var allowedBranchOverride = await resolver.CanAccessBranchAsync(
            _tenantId,
            _branchA,
            overridePermission: $"  {customOverride}  "
        );

        allowedBranchOverride.Should().BeTrue();
        await _audit
            .Received(1)
            .WriteLogAsync(
                Arg.Is<AuditLog>(log =>
                    log.EntityType == "BranchOperationalScopeOverride"
                    && log.ModuleTag == "Identity"
                    && log.UserId == _adminId
                    && log.TenantId == _tenantId
                    && IsValidAuditPermissionJson(log.NewValues, customOverride)
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task GetAccessibleBranchIdsAsync_IncludesOnlyActiveNonExpiredNonRevokedBranchGrants()
    {
        var revokedBranch = Guid.NewGuid();
        var expiredBranch = Guid.NewGuid();
        var deletedBranch = Guid.NewGuid();
        _grants
            .GetActiveForAdminAndTenantAsync(_adminId, _tenantId, Arg.Any<CancellationToken>())
            .Returns([
                CreateBranchGrant(_branchA),
                new OperationalScopeGrant
                {
                    Id = Guid.NewGuid(),
                    AdminId = _adminId,
                    TenantId = _tenantId,
                    TargetKind = OperationalScopeTargetKind.Site,
                    TargetId = _branchB,
                    GrantedAt = DateTime.UtcNow,
                },
                CreateBranchGrant(revokedBranch, isRevoked: true),
                CreateBranchGrant(expiredBranch, expiresAt: DateTime.UtcNow.AddMinutes(-5)),
                CreateBranchGrant(deletedBranch, isDeleted: true),
            ]);
        var resolver = CreateResolver();

        var result = await resolver.GetAccessibleBranchIdsAsync(
            _tenantId,
            [_branchA, _branchB, revokedBranch, expiredBranch, deletedBranch]
        );

        result.Should().BeEquivalentTo([_branchA]);
    }

    [Fact]
    public async Task GetAccessibleBranchIdsAsync_IncludesVerifiedHomeBranchFallbackAndRejectsUnverifiedUnit()
    {
        var unverifiedForeignUnit = Guid.NewGuid();
        _staffReader
            .GetAssignedOrganizationUnitIdsForUserAsync(
                _tenantId,
                _adminId,
                Arg.Any<CancellationToken>()
            )
            .Returns([_branchA, unverifiedForeignUnit]);
        _branchVerifier
            .VerifyAsync(_tenantId, "Branch", _branchA, Arg.Any<CancellationToken>())
            .Returns(new OperationalScopeTargetOwnershipResult(true));
        _branchVerifier
            .VerifyAsync(_tenantId, "Branch", unverifiedForeignUnit, Arg.Any<CancellationToken>())
            .Returns(new OperationalScopeTargetOwnershipResult(false));
        var resolver = CreateResolver();

        var accessible = await resolver.GetAccessibleBranchIdsAsync(
            _tenantId,
            [_branchA, unverifiedForeignUnit, _branchB]
        );

        accessible.Should().BeEquivalentTo([_branchA]);
    }

    [Fact]
    public async Task GrantOperationalScope_BranchCeilingEnforcedBeforeNullCoordinatesBypass()
    {
        var grants = Substitute.For<IOperationalScopeGrantRepository>();
        var admins = Substitute.For<IUserRepository>();
        var memberships = Substitute.For<ITenantMembershipRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var ids = Substitute.For<IIdEncryptionService>();
        var localizer = Substitute.For<ILocalizer>();
        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        var verifier = Substitute.For<IOperationalScopeTargetOwnershipVerifier>();

        var unownedBranch = Guid.NewGuid();
        ids.TryDecrypt("peer").Returns(_peerId);
        ids.TryDecrypt("branch-allowed").Returns(_branchA);
        ids.TryDecrypt("branch-denied").Returns(_branchB);
        ids.TryDecrypt("branch-unowned").Returns(unownedBranch);
        ids.Encrypt(Arg.Any<Guid>()).Returns("enc-branch-grant");
        _currentUser.HasPermission("identity_context.scopes_manage").Returns(true);
        admins
            .GetByIdAsync(_peerId, Arg.Any<CancellationToken>())
            .Returns(new global::Identity.Domain.Entities.User { Id = _peerId, TenantId = _tenantId });

        // Branch ownership verifiers intentionally return TargetCoordinates = null.
        verifier
            .VerifyAsync(_tenantId, "Branch", _branchB, Arg.Any<CancellationToken>())
            .Returns(new OperationalScopeTargetOwnershipResult(true, TargetCoordinates: null));
        verifier
            .VerifyAsync(_tenantId, "Branch", _branchA, Arg.Any<CancellationToken>())
            .Returns(new OperationalScopeTargetOwnershipResult(true, TargetCoordinates: null));
        verifier
            .VerifyAsync(_tenantId, "Branch", unownedBranch, Arg.Any<CancellationToken>())
            .Returns(new OperationalScopeTargetOwnershipResult(false, TargetCoordinates: null));

        scopeResolver
            .CanAccessBranchAsync(
                _tenantId,
                _branchB,
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(false);
        scopeResolver
            .CanAccessBranchAsync(
                _tenantId,
                _branchA,
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var handler = new GrantOperationalScopeCommandHandler(
            grants,
            admins,
            memberships,
            uow,
            _currentUser,
            ids,
            localizer,
            targetVerifiers: [verifier],
            scopeAccessResolver: scopeResolver
        );

        var notFound = await handler.Handle(
            new GrantOperationalScopeCommand(
                "peer",
                OperationalScopeTargetKind.Branch,
                "branch-unowned",
                "cover",
                null
            ),
            CancellationToken.None
        );
        var forbidden = await handler.Handle(
            new GrantOperationalScopeCommand(
                "peer",
                OperationalScopeTargetKind.Branch,
                "branch-denied",
                "escalate",
                null
            ),
            CancellationToken.None
        );
        var granted = await handler.Handle(
            new GrantOperationalScopeCommand(
                "peer",
                OperationalScopeTargetKind.Branch,
                "branch-allowed",
                "shift cover",
                null
            ),
            CancellationToken.None
        );

        notFound.IsFailure.Should().BeTrue();
        notFound.Error.Code.Should().Be(ErrorCodes.NotFound);
        forbidden.IsFailure.Should().BeTrue();
        forbidden.Error.Code.Should().Be(ErrorCodes.Forbidden);
        granted.IsSuccess.Should().BeTrue();
        granted.Value.Should().Be("enc-branch-grant");
        await grants
            .Received(1)
            .AddAsync(
                Arg.Is<OperationalScopeGrant>(g =>
                    g.TargetKind == OperationalScopeTargetKind.Branch && g.TargetId == _branchA
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task HasTenantWideScopeAsync_EnforcesRootNonPatOwnerOverrideAndTenantContextGrant()
    {
        var resolver = CreateResolver();

        // 1. Restricted operator with only single-branch grant has branch access, NOT tenant-wide scope
        _grants
            .GetActiveForAdminAndTenantAsync(_adminId, _tenantId, Arg.Any<CancellationToken>())
            .Returns([CreateBranchGrant(_branchA)]);
        (await resolver.CanAccessBranchAsync(_tenantId, _branchA)).Should().BeTrue();
        (await resolver.HasTenantWideScopeAsync(_tenantId)).Should().BeFalse();

        // 2. venue.scope.override never grants tenant-wide branch scope
        _currentUser.HasPermissionForTenant("venue.scope.override", _tenantId).Returns(true);
        (await resolver.HasTenantWideScopeAsync(_tenantId)).Should().BeFalse();

        // 3. Active TenantContext grant confers tenant-wide scope (unless PAT)
        _grants
            .HasActiveTenantContextGrantAsync(_adminId, _tenantId, Arg.Any<CancellationToken>())
            .Returns(true);
        (await resolver.HasTenantWideScopeAsync(_tenantId)).Should().BeTrue();
        _currentUser.IsPersonalAccessToken.Returns(true);
        (await resolver.HasTenantWideScopeAsync(_tenantId)).Should().BeFalse();
        _currentUser.IsPersonalAccessToken.Returns(false);
        _grants
            .HasActiveTenantContextGrantAsync(_adminId, _tenantId, Arg.Any<CancellationToken>())
            .Returns(false);

        // 4. Non-PAT, non-membership owner has tenant-wide scope; PAT owner does not
        _admins
            .GetProtectedAdminAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns(new global::Identity.Domain.Entities.User { Id = _adminId });
        (await resolver.HasTenantWideScopeAsync(_tenantId)).Should().BeTrue();
        _currentUser.IsPersonalAccessToken.Returns(true);
        (await resolver.HasTenantWideScopeAsync(_tenantId)).Should().BeFalse();
        _currentUser.IsPersonalAccessToken.Returns(false);
        _admins
            .GetProtectedAdminAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns((global::Identity.Domain.Entities.User?)null);

        // 5. Explicit branches.scope-override permission grants tenant-wide scope
        _currentUser.HasPermissionForTenant("branches.scope-override", _tenantId).Returns(true);
        (await resolver.HasTenantWideScopeAsync(_tenantId)).Should().BeTrue();
    }

    [Fact]
    public async Task CanAccessBranchAsync_PersonalAccessTokenOwner_AndFutureDatedGrant_AreDenied()
    {
        _admins
            .GetProtectedAdminAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns(new global::Identity.Domain.Entities.User { Id = _adminId });
        _currentUser.IsPersonalAccessToken.Returns(true);
        var resolver = CreateResolver();

        (await resolver.CanAccessBranchAsync(_tenantId, _branchA)).Should().BeFalse();

        _admins
            .GetProtectedAdminAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns((global::Identity.Domain.Entities.User?)null);
        _currentUser.IsPersonalAccessToken.Returns(false);

        var futureGrant = new OperationalScopeGrant
        {
            AdminId = _adminId,
            TenantId = _tenantId,
            TargetKind = OperationalScopeTargetKind.Branch,
            TargetId = _branchA,
            GrantedAt = DateTime.UtcNow.AddMinutes(10),
        };
        _grants
            .GetActiveForAdminAndTenantAsync(_adminId, _tenantId, Arg.Any<CancellationToken>())
            .Returns([futureGrant]);

        (await resolver.CanAccessBranchAsync(_tenantId, _branchA)).Should().BeFalse();
    }

    [Fact]
    public async Task GetAccessibleBranchIdsAsync_PrefersPersonnelDirectoryReaderOverStaffReader()
    {
        var personnelReader = Substitute.For<IPersonnelDirectoryReader>();
        personnelReader
            .GetAssignedOrganizationUnitIdsForUserAsync(
                _tenantId,
                _adminId,
                Arg.Any<CancellationToken>()
            )
            .Returns([_branchB]);
        _staffReader
            .GetAssignedOrganizationUnitIdsForUserAsync(
                _tenantId,
                _adminId,
                Arg.Any<CancellationToken>()
            )
            .Returns([_branchA]);
        _branchVerifier
            .VerifyAsync(_tenantId, "Branch", _branchB, Arg.Any<CancellationToken>())
            .Returns(new OperationalScopeTargetOwnershipResult(true, TargetCoordinates: null));

        var resolver = CreateResolver(personnelReader);
        var accessible = await resolver.GetAccessibleBranchIdsAsync(
            _tenantId,
            [_branchA, _branchB]
        );

        accessible.Should().BeEquivalentTo([_branchB]);
        await _staffReader
            .DidNotReceive()
            .GetAssignedOrganizationUnitIdsForUserAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task OperationalScopeGrantRepository_And_AdminReader_ExcludeFutureDatedRevokedAndDeletedGrants()
    {
        using var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();

        var options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseSqlite(conn)
            .Options;
        var tenantUser = Substitute.For<ICurrentUser>();
        tenantUser.TenantId.Returns((Guid?)_tenantId);

        await using var db = new SqlServerIdentityDbContext(
            options,
            new DatabaseOptions { Provider = "SqlServer" },
            tenantUser
        );
        await db.Database.EnsureCreatedAsync();

        var now = DateTime.UtcNow;
        var tenant = CreateTenant(_tenantId, VenueOperatorScopeMode.Restricted);
        var role = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Code = "BRANCH_OP",
            NameEn = "Branch Operator",
            NameAr = "Branch Operator",
            IsActive = true,
        };
        var perm = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "hrms.leave",
            Action = "approve",
            NameEn = "Approve Leave",
            NameAr = "Approve Leave",
        };
        var rolePerm = new RolePermission
        {
            Id = Guid.NewGuid(),
            RoleId = role.Id,
            PermissionId = perm.Id,
            IsActive = true,
        };
        var adminActiveGrant = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Username = "active.op",
            Email = "active@corp.test",
            PasswordHash = "x",
            IsActive = true,
        };
        var adminFutureGrant = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Username = "future.op",
            Email = "future@corp.test",
            PasswordHash = "x",
            IsActive = true,
        };

        var adminRevokedGrant = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Username = "revoked.op",
            Email = "revoked@corp.test",
            PasswordHash = "x",
            IsActive = true,
        };
        var adminDeletedGrant = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Username = "deleted.op",
            Email = "deleted@corp.test",
            PasswordHash = "x",
            IsActive = true,
        };

        db.Tenants.Add(tenant);
        db.Permissions.Add(perm);
        db.Roles.Add(role);
        db.RolePermissions.Add(rolePerm);
        db.Users.AddRange(
            adminActiveGrant,
            adminFutureGrant,
            adminRevokedGrant,
            adminDeletedGrant
        );
        db.AdminRoles.AddRange(
            new UserRole
            {
                Id = Guid.NewGuid(),
                AdminId = adminActiveGrant.Id,
                RoleId = role.Id,
                TenantId = _tenantId,
                IsActive = true,
            },
            new UserRole
            {
                Id = Guid.NewGuid(),
                AdminId = adminFutureGrant.Id,
                RoleId = role.Id,
                TenantId = _tenantId,
                IsActive = true,
            },
            new UserRole
            {
                Id = Guid.NewGuid(),
                AdminId = adminRevokedGrant.Id,
                RoleId = role.Id,
                TenantId = _tenantId,
                IsActive = true,
            },
            new UserRole
            {
                Id = Guid.NewGuid(),
                AdminId = adminDeletedGrant.Id,
                RoleId = role.Id,
                TenantId = _tenantId,
                IsActive = true,
            }
        );
        db.OperationalScopeGrants.AddRange(
            new OperationalScopeGrant
            {
                Id = Guid.NewGuid(),
                AdminId = adminActiveGrant.Id,
                TenantId = _tenantId,
                TargetKind = OperationalScopeTargetKind.Branch,
                TargetId = _branchA,
                GrantedAt = now.AddMinutes(-5),
                GrantedByAdminId = Guid.NewGuid(),
            },
            new OperationalScopeGrant
            {
                Id = Guid.NewGuid(),
                AdminId = adminActiveGrant.Id,
                TenantId = _tenantId,
                TargetKind = OperationalScopeTargetKind.Branch,
                TargetId = _branchB,
                GrantedAt = now.AddMinutes(10),
                GrantedByAdminId = Guid.NewGuid(),
            },
            new OperationalScopeGrant
            {
                Id = Guid.NewGuid(),
                AdminId = adminActiveGrant.Id,
                TenantId = _tenantId,
                TargetKind = OperationalScopeTargetKind.Branch,
                TargetId = Guid.NewGuid(),
                GrantedAt = now.AddMinutes(-10),
                IsRevoked = true,
                GrantedByAdminId = Guid.NewGuid(),
            },
            new OperationalScopeGrant
            {
                Id = Guid.NewGuid(),
                AdminId = adminActiveGrant.Id,
                TenantId = _tenantId,
                TargetKind = OperationalScopeTargetKind.Branch,
                TargetId = Guid.NewGuid(),
                GrantedAt = now.AddMinutes(-10),
                IsDeleted = true,
                GrantedByAdminId = Guid.NewGuid(),
            },
            new OperationalScopeGrant
            {
                Id = Guid.NewGuid(),
                AdminId = adminActiveGrant.Id,
                TenantId = _tenantId,
                TargetKind = OperationalScopeTargetKind.Branch,
                TargetId = Guid.NewGuid(),
                GrantedAt = now.AddMinutes(-10),
                ExpiresAt = now.AddMinutes(-1),
                GrantedByAdminId = Guid.NewGuid(),
            },
            new OperationalScopeGrant
            {
                Id = Guid.NewGuid(),
                AdminId = adminFutureGrant.Id,
                TenantId = _tenantId,
                TargetKind = OperationalScopeTargetKind.Branch,
                TargetId = _branchA,
                GrantedAt = now.AddMinutes(10),
                GrantedByAdminId = Guid.NewGuid(),
            },
            new OperationalScopeGrant
            {
                Id = Guid.NewGuid(),
                AdminId = adminRevokedGrant.Id,
                TenantId = _tenantId,
                TargetKind = OperationalScopeTargetKind.Branch,
                TargetId = _branchA,
                GrantedAt = now.AddMinutes(-5),
                IsRevoked = true,
                GrantedByAdminId = Guid.NewGuid(),
            },
            new OperationalScopeGrant
            {
                Id = Guid.NewGuid(),
                AdminId = adminDeletedGrant.Id,
                TenantId = _tenantId,
                TargetKind = OperationalScopeTargetKind.Branch,
                TargetId = _branchA,
                GrantedAt = now.AddMinutes(-5),
                IsDeleted = true,
                GrantedByAdminId = Guid.NewGuid(),
            }
        );
        await db.SaveChangesAsync();

        var repo = new OperationalScopeGrantRepository(db);
        var activeGrants = await repo.GetActiveForAdminAndTenantAsync(
            adminActiveGrant.Id,
            _tenantId
        );
        activeGrants.Should().ContainSingle();
        activeGrants[0].TargetId.Should().Be(_branchA);

        var adminReader = new UserReader(Substitute.For<IUserRepository>(), db);
        var branchAdmins = await adminReader.GetAdminsWithPermissionAsync(
            _tenantId,
            "hrms.leave.approve",
            _branchA
        );
        branchAdmins.Select(a => a.AdminId).Should().BeEquivalentTo([adminActiveGrant.Id]);
    }

    [Fact]
    public async Task GetAccessibleBranchIdsAsync_FallsBackToStaffReader_WhenCompositePersonnelReaderHasNoRegisteredSources()
    {
        var tenant = CreateTenant(_tenantId, VenueOperatorScopeMode.Restricted);
        _tenants.GetByIdWithSettingsAsync(_tenantId, Arg.Any<CancellationToken>()).Returns(tenant);
        _grants
            .GetActiveForAdminAndTenantAsync(_adminId, _tenantId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<OperationalScopeGrant>());
        _staffReader
            .GetAssignedOrganizationUnitIdsForUserAsync(
                _tenantId,
                _adminId,
                Arg.Any<CancellationToken>()
            )
            .Returns([_branchA]);
        _branchVerifier
            .VerifyAsync(_tenantId, "Branch", _branchA, Arg.Any<CancellationToken>())
            .Returns(new OperationalScopeTargetOwnershipResult(true, TargetCoordinates: null));

        var emptySources = Array.Empty<IPersonnelDirectorySource>();
        var compositeReader = new Core.Application.Services.CompositePersonnelDirectoryReader(
            emptySources,
            Substitute.For<IFeatureChecker>()
        );
        var resolver = CreateResolver(compositeReader, emptySources);

        var accessible = await resolver.GetAccessibleBranchIdsAsync(
            _tenantId,
            [_branchA, _branchB]
        );

        accessible.Should().BeEquivalentTo([_branchA]);
        await _staffReader
            .Received(1)
            .GetAssignedOrganizationUnitIdsForUserAsync(
                _tenantId,
                _adminId,
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task GetAccessibleBranchIdsAsync_DoesNotFallBackToStaffReader_WhenPersonnelSourcesExistAndHrmsDisabled()
    {
        var tenant = CreateTenant(_tenantId, VenueOperatorScopeMode.Restricted);
        _tenants.GetByIdWithSettingsAsync(_tenantId, Arg.Any<CancellationToken>()).Returns(tenant);
        _grants
            .GetActiveForAdminAndTenantAsync(_adminId, _tenantId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<OperationalScopeGrant>());
        _staffReader
            .GetAssignedOrganizationUnitIdsForUserAsync(
                _tenantId,
                _adminId,
                Arg.Any<CancellationToken>()
            )
            .Returns([_branchA]);

        var hrmsSource = Substitute.For<IPersonnelDirectorySource>();
        hrmsSource.Source.Returns(PersonnelSource.Hrms);
        hrmsSource.RequiredFeatureFlag.Returns("Hrms.Enabled");
        hrmsSource
            .GetAssignedOrganizationUnitIdsForUserAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([_branchA]);

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(_tenantId, "Hrms.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);

        IPersonnelDirectorySource[] sources = [hrmsSource];
        var compositeReader = new Core.Application.Services.CompositePersonnelDirectoryReader(
            sources,
            featureChecker
        );
        var resolver = CreateResolver(compositeReader, sources);

        var accessible = await resolver.GetAccessibleBranchIdsAsync(
            _tenantId,
            [_branchA, _branchB]
        );

        accessible.Should().BeEmpty();
        await _staffReader
            .DidNotReceive()
            .GetAssignedOrganizationUnitIdsForUserAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            );
        await hrmsSource
            .DidNotReceive()
            .GetAssignedOrganizationUnitIdsForUserAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            );
    }

    private OperationalScopeAccessResolver CreateResolver(
        IPersonnelDirectoryReader? personnelReader = null,
        IEnumerable<IPersonnelDirectorySource>? personnelSources = null
    ) =>
        new(
            _currentUser,
            _tenants,
            _admins,
            _grants,
            _audit,
            _staffReader,
            [_branchVerifier],
            personnelReader,
            personnelSources
        );

    private OperationalScopeGrant CreateBranchGrant(
        Guid branchId,
        bool isRevoked = false,
        bool isDeleted = false,
        DateTime? expiresAt = null
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            AdminId = _adminId,
            TenantId = _tenantId,
            TargetKind = OperationalScopeTargetKind.Branch,
            TargetId = branchId,
            IsRevoked = isRevoked,
            IsDeleted = isDeleted,
            ExpiresAt = expiresAt,
            GrantedAt = DateTime.UtcNow,
        };

    private static Tenant CreateTenant(Guid tenantId, VenueOperatorScopeMode mode) =>
        new()
        {
            Id = tenantId,
            Name = "Academy Tenant",
            Code = $"ACAD-{tenantId.ToString("N")[..6]}",
            IsActive = true,
            Settings = new TenantSettings { TenantId = tenantId, VenueOperatorScopeMode = mode },
        };

    private static bool IsValidAuditPermissionJson(string? json, string expectedPermission)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.TryGetProperty("permission", out var prop)
            && prop.GetString() == expectedPermission;
    }
}
