using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using NSubstitute;
using OrganizationCore.Application.Abstractions;
using OrganizationCore.Application.Commands;
using OrganizationCore.Application.Events;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Events;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Tests.Commands;

/// <summary>
/// Verifies <see cref="UpsertTeamMemberCommandHandler"/> and <see cref="RevokeTeamMemberCommandHandler"/>
/// bump <see cref="IOperationalScopeCacheStampService"/> for affected administrators on persisted writes
/// and skip cache-stamp bumps on authorization refusal.
/// </summary>
public sealed class TeamMembershipScopeStampTests
{
    [Fact]
    public async Task UpsertAndRevokeTeamMember_BumpOperationalScopeStamp_OnlyAfterPersistingChanges()
    {
        var tenantId = Guid.NewGuid();
        var teamId = Guid.NewGuid();
        var deptId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var callerId = Guid.NewGuid();
        var targetAdminId = Guid.NewGuid();

        var teamRepo = Substitute.For<ITeamRepository>();
        var membershipRepo = Substitute.For<ITeamMembershipRepository>();
        var uow = Substitute.For<IOrganizationCoreUnitOfWork>();
        var ids = Substitute.For<IIdEncryptionService>();
        var currentUser = Substitute.For<ICurrentUser>();
        var adminReader = Substitute.For<IUserReader>();
        var deptRepo = Substitute.For<IDepartmentRepository>();
        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        var scopeStamp = Substitute.For<IOperationalScopeCacheStampService>();

        ids.TryDecrypt("enc-team").Returns(teamId);
        ids.TryDecrypt("enc-admin").Returns(targetAdminId);
        ids.Encrypt(Arg.Any<Guid>()).Returns("enc-membership");

        currentUser.Id.Returns(callerId);
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.IsSystemProtectedAdmin.Returns(true);
        currentUser.HasPermissionForTenant("teams.update", tenantId).Returns(true);

        var team = new Team
        {
            Id = teamId,
            TenantId = tenantId,
            DepartmentId = deptId,
            Name = "Operations",
        };
        teamRepo.GetByIdAsync(teamId, Arg.Any<CancellationToken>()).Returns(team);
        deptRepo
            .GetByIdAsync(deptId, Arg.Any<CancellationToken>())
            .Returns(
                new Department
                {
                    Id = deptId,
                    TenantId = tenantId,
                    BranchId = branchId,
                    Name = "Ops",
                }
            );
        scopeResolver
            .CanAccessBranchAsync(
                tenantId,
                branchId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        adminReader
            .GetByIdAsync(tenantId, targetAdminId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new UserSummary(targetAdminId, tenantId, "ops-admin", "ops@test.local")
                )
            );

        var upsertHandler = new UpsertTeamMemberCommandHandler(
            teamRepo,
            membershipRepo,
            uow,
            ids,
            currentUser,
            adminReader,
            deptRepo,
            scopeResolver,
            scopeStamp
        );

        var createResult = await upsertHandler.Handle(
            new UpsertTeamMemberCommand("enc-team", "enc-admin"),
            CancellationToken.None
        );

        createResult.IsSuccess.Should().BeTrue();
        await scopeStamp
            .Received(1)
            .BumpAsync(targetAdminId, tenantId, Arg.Any<CancellationToken>());

        var existing = new TeamMembership
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            TeamId = teamId,
            UserId = targetAdminId,
            IsActive = true,
        };
        membershipRepo
            .GetByTeamAndUserAsync(teamId, targetAdminId, Arg.Any<CancellationToken>())
            .Returns(existing);

        var updateResult = await upsertHandler.Handle(
            new UpsertTeamMemberCommand("enc-team", "enc-admin", IsLead: true),
            CancellationToken.None
        );

        updateResult.IsSuccess.Should().BeTrue();
        await scopeStamp
            .Received(2)
            .BumpAsync(targetAdminId, tenantId, Arg.Any<CancellationToken>());

        var revokeHandler = new RevokeTeamMemberCommandHandler(
            teamRepo,
            membershipRepo,
            uow,
            ids,
            currentUser,
            deptRepo,
            scopeResolver,
            scopeStamp
        );

        var revokeResult = await revokeHandler.Handle(
            new RevokeTeamMemberCommand("enc-team", "enc-admin"),
            CancellationToken.None
        );

        revokeResult.IsSuccess.Should().BeTrue();
        await scopeStamp
            .Received(3)
            .BumpAsync(targetAdminId, tenantId, Arg.Any<CancellationToken>());

        Received.InOrder(() =>
        {
            uow.SaveChangesAsync(Arg.Any<CancellationToken>());
            scopeStamp.BumpAsync(targetAdminId, tenantId, Arg.Any<CancellationToken>());
            uow.SaveChangesAsync(Arg.Any<CancellationToken>());
            scopeStamp.BumpAsync(targetAdminId, tenantId, Arg.Any<CancellationToken>());
            uow.SaveChangesAsync(Arg.Any<CancellationToken>());
            scopeStamp.BumpAsync(targetAdminId, tenantId, Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task UpsertAndRevokeTeamMember_WhenSaveChangesFails_DoesNotBumpScopeStamp()
    {
        var tenantId = Guid.NewGuid();
        var teamId = Guid.NewGuid();
        var deptId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var callerId = Guid.NewGuid();
        var targetAdminId = Guid.NewGuid();

        var teamRepo = Substitute.For<ITeamRepository>();
        var membershipRepo = Substitute.For<ITeamMembershipRepository>();
        var uow = Substitute.For<IOrganizationCoreUnitOfWork>();
        var ids = Substitute.For<IIdEncryptionService>();
        var currentUser = Substitute.For<ICurrentUser>();
        var adminReader = Substitute.For<IUserReader>();
        var deptRepo = Substitute.For<IDepartmentRepository>();
        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        var scopeStamp = Substitute.For<IOperationalScopeCacheStampService>();

        ids.TryDecrypt("enc-team").Returns(teamId);
        ids.TryDecrypt("enc-admin").Returns(targetAdminId);

        currentUser.Id.Returns(callerId);
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.IsSystemProtectedAdmin.Returns(true);
        currentUser.HasPermissionForTenant("teams.update", tenantId).Returns(true);

        teamRepo
            .GetByIdAsync(teamId, Arg.Any<CancellationToken>())
            .Returns(
                new Team
                {
                    Id = teamId,
                    TenantId = tenantId,
                    DepartmentId = deptId,
                    Name = "Operations",
                }
            );
        deptRepo
            .GetByIdAsync(deptId, Arg.Any<CancellationToken>())
            .Returns(
                new Department
                {
                    Id = deptId,
                    TenantId = tenantId,
                    BranchId = branchId,
                    Name = "Ops",
                }
            );
        scopeResolver
            .CanAccessBranchAsync(
                tenantId,
                branchId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        adminReader
            .GetByIdAsync(tenantId, targetAdminId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new UserSummary(targetAdminId, tenantId, "ops-admin", "ops@test.local")
                )
            );
        membershipRepo
            .GetByTeamAndUserAsync(teamId, targetAdminId, Arg.Any<CancellationToken>())
            .Returns(
                new TeamMembership
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    TeamId = teamId,
                    UserId = targetAdminId,
                    IsActive = true,
                }
            );

        uow.SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns<Task<int>>(_ =>
                Task.FromException<int>(new InvalidOperationException("DB down"))
            );

        var upsertHandler = new UpsertTeamMemberCommandHandler(
            teamRepo,
            membershipRepo,
            uow,
            ids,
            currentUser,
            adminReader,
            deptRepo,
            scopeResolver,
            scopeStamp
        );
        var revokeHandler = new RevokeTeamMemberCommandHandler(
            teamRepo,
            membershipRepo,
            uow,
            ids,
            currentUser,
            deptRepo,
            scopeResolver,
            scopeStamp
        );

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            upsertHandler.Handle(
                new UpsertTeamMemberCommand("enc-team", "enc-admin"),
                CancellationToken.None
            )
        );
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            revokeHandler.Handle(
                new RevokeTeamMemberCommand("enc-team", "enc-admin"),
                CancellationToken.None
            )
        );

        await scopeStamp
            .DidNotReceive()
            .BumpAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpsertAndRevokeTeamMember_WhenAuthorizationFails_DoesNotPersistOrBumpScopeStamp()
    {
        var tenantId = Guid.NewGuid();
        var teamId = Guid.NewGuid();
        var deptId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var targetAdminId = Guid.NewGuid();

        var teamRepo = Substitute.For<ITeamRepository>();
        var membershipRepo = Substitute.For<ITeamMembershipRepository>();
        var uow = Substitute.For<IOrganizationCoreUnitOfWork>();
        var ids = Substitute.For<IIdEncryptionService>();
        var currentUser = Substitute.For<ICurrentUser>();
        var adminReader = Substitute.For<IUserReader>();
        var deptRepo = Substitute.For<IDepartmentRepository>();
        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        var scopeStamp = Substitute.For<IOperationalScopeCacheStampService>();

        ids.TryDecrypt("enc-team").Returns(teamId);
        ids.TryDecrypt("enc-admin").Returns(targetAdminId);

        currentUser.Id.Returns(Guid.NewGuid());
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.IsSystemProtectedAdmin.Returns(false);

        teamRepo
            .GetByIdAsync(teamId, Arg.Any<CancellationToken>())
            .Returns(
                new Team
                {
                    Id = teamId,
                    TenantId = tenantId,
                    DepartmentId = deptId,
                    Name = "Operations",
                }
            );
        deptRepo
            .GetByIdAsync(deptId, Arg.Any<CancellationToken>())
            .Returns(
                new Department
                {
                    Id = deptId,
                    TenantId = tenantId,
                    BranchId = branchId,
                    Name = "Ops",
                }
            );

        var upsertHandler = new UpsertTeamMemberCommandHandler(
            teamRepo,
            membershipRepo,
            uow,
            ids,
            currentUser,
            adminReader,
            deptRepo,
            scopeResolver,
            scopeStamp
        );
        var revokeHandler = new RevokeTeamMemberCommandHandler(
            teamRepo,
            membershipRepo,
            uow,
            ids,
            currentUser,
            deptRepo,
            scopeResolver,
            scopeStamp
        );

        // Case 1: Missing teams.update permission
        currentUser.HasPermissionForTenant("teams.update", tenantId).Returns(false);
        (
            await upsertHandler.Handle(
                new UpsertTeamMemberCommand("enc-team", "enc-admin"),
                CancellationToken.None
            )
        )
            .IsFailure.Should()
            .BeTrue();
        (
            await revokeHandler.Handle(
                new RevokeTeamMemberCommand("enc-team", "enc-admin"),
                CancellationToken.None
            )
        )
            .IsFailure.Should()
            .BeTrue();

        // Case 2: Permission granted, but caller lacks branch scope access
        currentUser.HasPermissionForTenant("teams.update", tenantId).Returns(true);
        scopeResolver
            .CanAccessBranchAsync(
                tenantId,
                branchId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(false);
        var branchDeniedUpsert = await upsertHandler.Handle(
            new UpsertTeamMemberCommand("enc-team", "enc-admin"),
            CancellationToken.None
        );
        var branchDeniedRevoke = await revokeHandler.Handle(
            new RevokeTeamMemberCommand("enc-team", "enc-admin"),
            CancellationToken.None
        );
        branchDeniedUpsert.IsFailure.Should().BeTrue();
        branchDeniedUpsert.Error.Type.Should().Be(ErrorType.Forbidden);
        branchDeniedRevoke.IsFailure.Should().BeTrue();
        branchDeniedRevoke.Error.Type.Should().Be(ErrorType.Forbidden);

        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await scopeStamp
            .DidNotReceive()
            .BumpAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpsertAndRevokeTeamMember_WhenStampBumpThrowsPostCommit_PreservesCommittedResultAndQueuesOutboxReconciliation()
    {
        var tenantId = Guid.NewGuid();
        var teamId = Guid.NewGuid();
        var deptId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var callerId = Guid.NewGuid();
        var targetAdminId = Guid.NewGuid();

        var teamRepo = Substitute.For<ITeamRepository>();
        var membershipRepo = Substitute.For<ITeamMembershipRepository>();
        var uow = Substitute.For<IOrganizationCoreUnitOfWork>();
        var ids = Substitute.For<IIdEncryptionService>();
        var currentUser = Substitute.For<ICurrentUser>();
        var adminReader = Substitute.For<IUserReader>();
        var deptRepo = Substitute.For<IDepartmentRepository>();
        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        var scopeStamp = Substitute.For<IOperationalScopeCacheStampService>();
        var navStamp = Substitute.For<INavigationCacheStampService>();

        ids.TryDecrypt("enc-team").Returns(teamId);
        ids.TryDecrypt("enc-admin").Returns(targetAdminId);
        ids.Encrypt(Arg.Any<Guid>()).Returns("enc-membership");

        currentUser.Id.Returns(callerId);
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.IsSystemProtectedAdmin.Returns(true);
        currentUser.HasPermissionForTenant("teams.update", tenantId).Returns(true);

        teamRepo
            .GetByIdAsync(teamId, Arg.Any<CancellationToken>())
            .Returns(
                new Team
                {
                    Id = teamId,
                    TenantId = tenantId,
                    DepartmentId = deptId,
                    Name = "Operations",
                }
            );
        deptRepo
            .GetByIdAsync(deptId, Arg.Any<CancellationToken>())
            .Returns(
                new Department
                {
                    Id = deptId,
                    TenantId = tenantId,
                    BranchId = branchId,
                    Name = "Ops",
                }
            );
        scopeResolver
            .CanAccessBranchAsync(
                tenantId,
                branchId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        adminReader
            .GetByIdAsync(tenantId, targetAdminId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new UserSummary(targetAdminId, tenantId, "ops-admin", "ops@test.local")
                )
            );

        TeamMembership? created = null;
        membershipRepo
            .When(r => r.AddAsync(Arg.Any<TeamMembership>(), Arg.Any<CancellationToken>()))
            .Do(ci => created = ci.Arg<TeamMembership>());

        scopeStamp
            .BumpAsync(targetAdminId, tenantId, Arg.Any<CancellationToken>())
            .Returns(
                _ => Task.FromException(new InvalidOperationException("Redis down")),
                _ => Task.FromException(new InvalidOperationException("Redis down")),
                _ => Task.CompletedTask
            );

        var upsertHandler = new UpsertTeamMemberCommandHandler(
            teamRepo,
            membershipRepo,
            uow,
            ids,
            currentUser,
            adminReader,
            deptRepo,
            scopeResolver,
            scopeStamp
        );
        var createRes = await upsertHandler.Handle(
            new UpsertTeamMemberCommand("enc-team", "enc-admin"),
            CancellationToken.None
        );

        createRes.IsSuccess.Should().BeTrue();
        createRes.Value.Should().Be("enc-membership");
        await uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        created.Should().NotBeNull();
        var grantedEvt = created!
            .DomainEvents.OfType<TeamMembershipScopeChangedEvent>()
            .Should()
            .ContainSingle(e => !e.IsRevoked && e.UserId == targetAdminId && e.TenantId == tenantId)
            .Subject;

        created.ClearDomainEvents();
        membershipRepo
            .GetByTeamAndUserAsync(teamId, targetAdminId, Arg.Any<CancellationToken>())
            .Returns(created);

        var revokeHandler = new RevokeTeamMemberCommandHandler(
            teamRepo,
            membershipRepo,
            uow,
            ids,
            currentUser,
            deptRepo,
            scopeResolver,
            scopeStamp
        );
        var revokeRes = await revokeHandler.Handle(
            new RevokeTeamMemberCommand("enc-team", "enc-admin"),
            CancellationToken.None
        );

        revokeRes.IsSuccess.Should().BeTrue();
        await uow.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
        var revokedEvt = created
            .DomainEvents.OfType<TeamMembershipScopeChangedEvent>()
            .Should()
            .ContainSingle(e => e.IsRevoked && e.UserId == targetAdminId && e.TenantId == tenantId)
            .Subject;

        // Outbox processor replay reconciles stamp once Redis recovers without re-executing command handlers
        var outboxHandler = new TeamMembershipScopeChangedEventHandler(scopeStamp, navStamp);
        await outboxHandler.Handle(
            new Core.Application.Events.DomainEventNotification<TeamMembershipScopeChangedEvent>(
                revokedEvt
            ),
            CancellationToken.None
        );

        await scopeStamp
            .Received(3)
            .BumpAsync(targetAdminId, tenantId, Arg.Any<CancellationToken>());
        await navStamp.Received(1).BumpUserAsync(targetAdminId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public void TeamMembershipScopeChangedEvent_ShouldRoundTripUserId_ThroughCamelCaseOutboxJson()
    {
        var membershipId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var teamId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var evt = new TeamMembershipScopeChangedEvent(
            MembershipId: membershipId,
            TenantId: tenantId,
            TeamId: teamId,
            UserId: userId,
            IsRevoked: true
        );

        var options = new System.Text.Json.JsonSerializerOptions
        {
            PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
        };
        var json = System.Text.Json.JsonSerializer.Serialize(evt, options);
        json.Should().Contain("\"userId\"");
        json.Should().NotContain("\"adminId\"");

        var roundTripped =
            System.Text.Json.JsonSerializer.Deserialize<TeamMembershipScopeChangedEvent>(
                json,
                options
            );
        roundTripped.Should().NotBeNull();
        roundTripped!.UserId.Should().Be(userId);
        roundTripped.TenantId.Should().Be(tenantId);
        roundTripped.TeamId.Should().Be(teamId);
        roundTripped.MembershipId.Should().Be(membershipId);
        roundTripped.IsRevoked.Should().BeTrue();
    }
}
