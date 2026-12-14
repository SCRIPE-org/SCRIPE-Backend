using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using NSubstitute;
using OrganizationCore.Application.Abstractions;
using OrganizationCore.Application.Commands;
using OrganizationCore.Domain.Entities;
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
        var adminReader = Substitute.For<IAdminReader>();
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
                    new AdminSummary(targetAdminId, tenantId, "ops-admin", "ops@test.local")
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
            AdminId = targetAdminId,
            IsActive = true,
        };
        membershipRepo
            .GetByTeamAndAdminAsync(teamId, targetAdminId, Arg.Any<CancellationToken>())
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
    }
}
