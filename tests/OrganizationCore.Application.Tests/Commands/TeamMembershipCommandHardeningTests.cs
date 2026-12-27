using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using OrganizationCore.Application.Abstractions;
using OrganizationCore.Application.Commands;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Tests.Commands;

/// <summary>
/// Hardening regression tests for <see cref="UpsertTeamMemberCommandHandler"/> and
/// <see cref="RevokeTeamMemberCommandHandler"/> covering wire-ID encryption enforcement,
/// temporal bounds, branch operational scope, cross-tenant user isolation, and self-lead escalation.
/// </summary>
public sealed class TeamMembershipCommandHardeningTests
{
    private readonly ITeamRepository _teamRepository = Substitute.For<ITeamRepository>();
    private readonly ITeamMembershipRepository _membershipRepository =
        Substitute.For<ITeamMembershipRepository>();
    private readonly IOrganizationCoreUnitOfWork _unitOfWork =
        Substitute.For<IOrganizationCoreUnitOfWork>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IUserReader _userReader = Substitute.For<IUserReader>();
    private readonly IDepartmentRepository _departmentRepository =
        Substitute.For<IDepartmentRepository>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();

    [Fact]
    public async Task UpsertTeamMember_ShouldRejectRawUnencryptedGuid_WhenTryDecryptReturnsNull()
    {
        var rawTeamId = Guid.NewGuid().ToString("D");
        var rawUserId = Guid.NewGuid().ToString("D");
        _idEncryption.TryDecrypt(Arg.Any<string>()).Returns((Guid?)null);

        var handler = new UpsertTeamMemberCommandHandler(
            _teamRepository,
            _membershipRepository,
            _unitOfWork,
            _idEncryption,
            _currentUser,
            _userReader,
            _departmentRepository,
            _scopeResolver
        );

        var result = await handler.Handle(
            new UpsertTeamMemberCommand(rawTeamId, rawUserId),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpsertTeamMember_ShouldReturnNotFound_WhenTargetUserBelongsToForeignTenant()
    {
        var tenantId = Guid.NewGuid();
        var teamId = Guid.NewGuid();
        var deptId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var callerId = Guid.NewGuid();
        var foreignUserId = Guid.NewGuid();

        _idEncryption.TryDecrypt("enc-team").Returns(teamId);
        _idEncryption.TryDecrypt("enc-user").Returns(foreignUserId);
        _currentUser.Id.Returns(callerId);
        _currentUser.TenantId.Returns(tenantId);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        _currentUser.CanAccessTenant(tenantId).Returns(true);
        _currentUser.HasPermissionForTenant("teams.update", tenantId).Returns(true);

        _teamRepository
            .GetByIdAsync(teamId, Arg.Any<CancellationToken>())
            .Returns(
                new Team
                {
                    Id = teamId,
                    TenantId = tenantId,
                    DepartmentId = deptId,
                    Name = "Enterprise Desk",
                }
            );
        _departmentRepository
            .GetByIdAsync(deptId, Arg.Any<CancellationToken>())
            .Returns(
                new Department
                {
                    Id = deptId,
                    TenantId = tenantId,
                    BranchId = branchId,
                    Name = "Sales",
                }
            );
        _scopeResolver
            .CanAccessBranchAsync(
                tenantId,
                branchId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _userReader
            .GetByIdAsync(tenantId, foreignUserId, Arg.Any<CancellationToken>())
            .Returns(Result.Failure<UserSummary>(Error.NotFound(ErrorCodes.NotFound, "Missing")));

        var handler = new UpsertTeamMemberCommandHandler(
            _teamRepository,
            _membershipRepository,
            _unitOfWork,
            _idEncryption,
            _currentUser,
            _userReader,
            _departmentRepository,
            _scopeResolver
        );

        var result = await handler.Handle(
            new UpsertTeamMemberCommand("enc-team", "enc-user"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpsertTeamMember_ShouldDenySelfLeadEscalation_WithoutTeamsManagePermission()
    {
        var tenantId = Guid.NewGuid();
        var teamId = Guid.NewGuid();
        var deptId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var callerId = Guid.NewGuid();

        _idEncryption.TryDecrypt("enc-team").Returns(teamId);
        _idEncryption.TryDecrypt("enc-self").Returns(callerId);
        _currentUser.Id.Returns(callerId);
        _currentUser.TenantId.Returns(tenantId);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        _currentUser.CanAccessTenant(tenantId).Returns(true);
        _currentUser.IsSystemProtectedUser.Returns(false);
        _currentUser.HasPermissionForTenant("teams.update", tenantId).Returns(true);
        _currentUser.HasPermission("teams.manage").Returns(false);

        _teamRepository
            .GetByIdAsync(teamId, Arg.Any<CancellationToken>())
            .Returns(
                new Team
                {
                    Id = teamId,
                    TenantId = tenantId,
                    DepartmentId = deptId,
                    Name = "Enterprise Desk",
                }
            );
        _departmentRepository
            .GetByIdAsync(deptId, Arg.Any<CancellationToken>())
            .Returns(
                new Department
                {
                    Id = deptId,
                    TenantId = tenantId,
                    BranchId = branchId,
                    Name = "Sales",
                }
            );
        _scopeResolver
            .CanAccessBranchAsync(
                tenantId,
                branchId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _userReader
            .GetByIdAsync(tenantId, callerId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new UserSummary(callerId, tenantId, "rep@scripe.org", "rep@scripe.org")
                )
            );

        var handler = new UpsertTeamMemberCommandHandler(
            _teamRepository,
            _membershipRepository,
            _unitOfWork,
            _idEncryption,
            _currentUser,
            _userReader,
            _departmentRepository,
            _scopeResolver
        );

        var result = await handler.Handle(
            new UpsertTeamMemberCommand("enc-team", "enc-self", IsLead: true),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpsertTeamMember_ShouldRejectInvertedValidityWindow()
    {
        var tenantId = Guid.NewGuid();
        var teamId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var callerId = Guid.NewGuid();

        _idEncryption.TryDecrypt("enc-team").Returns(teamId);
        _idEncryption.TryDecrypt("enc-user").Returns(userId);
        _currentUser.Id.Returns(callerId);
        _currentUser.TenantId.Returns(tenantId);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        _currentUser.CanAccessTenant(tenantId).Returns(true);
        _currentUser.HasPermissionForTenant("teams.update", tenantId).Returns(true);

        _teamRepository
            .GetByIdAsync(teamId, Arg.Any<CancellationToken>())
            .Returns(
                new Team
                {
                    Id = teamId,
                    TenantId = tenantId,
                    Name = "Pods",
                }
            );

        var handler = new UpsertTeamMemberCommandHandler(
            _teamRepository,
            _membershipRepository,
            _unitOfWork,
            _idEncryption,
            _currentUser
        );

        var from = new DateTime(2026, 6, 10, 0, 0, 0, DateTimeKind.Utc);
        var to = from.AddMinutes(-1);

        var result = await handler.Handle(
            new UpsertTeamMemberCommand(
                "enc-team",
                "enc-user",
                ValidFromUtc: from,
                ValidToUtc: to
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
    }

    [Fact]
    public async Task RevokeTeamMember_ShouldForbidOutOfBranchOperator()
    {
        var tenantId = Guid.NewGuid();
        var teamId = Guid.NewGuid();
        var deptId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        _idEncryption.TryDecrypt("enc-team").Returns(teamId);
        _idEncryption.TryDecrypt("enc-user").Returns(userId);
        _currentUser.HasPermissionForTenant("teams.update", tenantId).Returns(true);

        _teamRepository
            .GetByIdAsync(teamId, Arg.Any<CancellationToken>())
            .Returns(
                new Team
                {
                    Id = teamId,
                    TenantId = tenantId,
                    DepartmentId = deptId,
                    Name = "Alexandria Desk",
                }
            );
        _departmentRepository
            .GetByIdAsync(deptId, Arg.Any<CancellationToken>())
            .Returns(
                new Department
                {
                    Id = deptId,
                    TenantId = tenantId,
                    BranchId = branchId,
                    Name = "Regional Sales",
                }
            );
        _scopeResolver
            .CanAccessBranchAsync(
                tenantId,
                branchId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var handler = new RevokeTeamMemberCommandHandler(
            _teamRepository,
            _membershipRepository,
            _unitOfWork,
            _idEncryption,
            _currentUser,
            _departmentRepository,
            _scopeResolver
        );

        var result = await handler.Handle(
            new RevokeTeamMemberCommand("enc-team", "enc-user"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
