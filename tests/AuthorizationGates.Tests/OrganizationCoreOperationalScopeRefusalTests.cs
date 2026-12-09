using AstraFlow.Assertions;
using AstraFlow.Mapper;
using AstraFlow.Testing;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Security;
using NSubstitute;
using OrganizationCore.Application.Abstractions;
using OrganizationCore.Application.Commands;
using OrganizationCore.Application.Queries;
using OrganizationCore.Application.Services;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;
using TestCommon.Authorization;

namespace AuthorizationGates.Tests;

/// <summary>
/// Proves every OrganizationCore detail query and structural mutation handler refuses callers
/// operating outside their granted operational branch scope or via unpermitted PAT/tenantless
/// bypasses.
/// </summary>
public sealed class OrganizationCoreOperationalScopeRefusalTests
{
    private readonly PassthroughLocalizer _l = new();
    private readonly FakeIdEncryptionService _enc = new();
    private readonly SecureIdMapper _ids;
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _allowedBranchId = Guid.NewGuid();
    private readonly Guid _forbiddenBranchId = Guid.NewGuid();
    private readonly IOperationalScopeAccessResolver _branchAResolver =
        Substitute.For<IOperationalScopeAccessResolver>();

    public OrganizationCoreOperationalScopeRefusalTests()
    {
        _ids = new SecureIdMapper(new ScripeSecureIdCodec(_enc));
        _branchAResolver
            .HasTenantWideScopeAsync(
                _tenantId,
                OrganizationBranchScopeHelper.BranchOverridePermission,
                Arg.Any<CancellationToken>()
            )
            .Returns(false);
        _branchAResolver
            .CanAccessBranchAsync(
                _tenantId,
                _allowedBranchId,
                OrganizationBranchScopeHelper.BranchOverridePermission,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _branchAResolver
            .CanAccessBranchAsync(
                _tenantId,
                _forbiddenBranchId,
                OrganizationBranchScopeHelper.BranchOverridePermission,
                Arg.Any<CancellationToken>()
            )
            .Returns(false);
    }

    private ICurrentUser BranchACaller(params string[] permissions) =>
        FakeCurrentUser.Authenticated().ForTenant(_tenantId).WithPermissions(permissions);

    private static IFeatureChecker UnlimitedFeatures()
    {
        var checker = Substitute.For<IFeatureChecker>();
        checker
            .IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);
        checker
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);
        return checker;
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetBranchByIdQueryHandler),
        "Refuses cross-branch and tenantless non-protected-admin branch detail reads"
    )]
    public async Task GetBranchById_ShouldRefuse_UnauthorizedBranchAndTenantlessCaller()
    {
        var branchB = new Branch
        {
            Id = _forbiddenBranchId,
            TenantId = _tenantId,
            Name = "B",
        };
        var repo = Substitute.For<IBranchRepository>();
        repo.GetByIdAsync(branchB.Id, Arg.Any<CancellationToken>()).Returns(branchB);

        var branchHandler = new GetBranchByIdQueryHandler(
            repo,
            _enc,
            _ids,
            _l,
            BranchACaller("branches.view"),
            _branchAResolver
        );
        var crossBranch = await branchHandler.Handle(
            new GetBranchByIdQuery(_enc.Encrypt(branchB.Id)),
            CancellationToken.None
        );

        var tenantlessHandler = new GetBranchByIdQueryHandler(
            repo,
            _enc,
            _ids,
            _l,
            FakeCurrentUser.Authenticated(),
            _branchAResolver
        );
        var tenantless = await tenantlessHandler.Handle(
            new GetBranchByIdQuery(_enc.Encrypt(branchB.Id)),
            CancellationToken.None
        );

        crossBranch.IsSuccess.Should().BeFalse();
        crossBranch.Error.Type.Should().Be(ErrorType.Forbidden);
        tenantless.IsSuccess.Should().BeFalse();
        tenantless.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetSiteByIdQueryHandler),
        "Refuses cross-branch and tenantless non-protected-admin site detail reads"
    )]
    public async Task GetSiteById_ShouldRefuse_UnauthorizedBranchAndTenantlessCaller()
    {
        var siteB = new Site
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            BranchId = _forbiddenBranchId,
            Name = "Site B",
        };
        var repo = Substitute.For<ISiteRepository>();
        repo.GetByIdAsync(siteB.Id, Arg.Any<CancellationToken>()).Returns(siteB);

        var branchHandler = new GetSiteByIdQueryHandler(
            repo,
            _enc,
            _ids,
            _l,
            BranchACaller("sites.view"),
            _branchAResolver
        );
        var crossBranch = await branchHandler.Handle(
            new GetSiteByIdQuery(_enc.Encrypt(siteB.Id)),
            CancellationToken.None
        );

        var tenantlessHandler = new GetSiteByIdQueryHandler(
            repo,
            _enc,
            _ids,
            _l,
            FakeCurrentUser.Authenticated(),
            _branchAResolver
        );
        var tenantless = await tenantlessHandler.Handle(
            new GetSiteByIdQuery(_enc.Encrypt(siteB.Id)),
            CancellationToken.None
        );

        crossBranch.IsSuccess.Should().BeFalse();
        crossBranch.Error.Type.Should().Be(ErrorType.Forbidden);
        tenantless.IsSuccess.Should().BeFalse();
        tenantless.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetTeamByIdQueryHandler),
        "Refuses cross-branch and tenantless non-protected-admin team detail reads"
    )]
    public async Task GetTeamById_ShouldRefuse_UnauthorizedBranchAndTenantlessCaller()
    {
        var deptB = new Department
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            BranchId = _forbiddenBranchId,
            Name = "Dept B",
        };
        var teamB = new Team
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            DepartmentId = deptB.Id,
            Name = "Team B",
        };
        var repo = Substitute.For<ITeamRepository>();
        repo.GetByIdAsync(teamB.Id, Arg.Any<CancellationToken>()).Returns(teamB);
        var deptRepo = Substitute.For<IDepartmentRepository>();
        deptRepo.GetByIdAsync(deptB.Id, Arg.Any<CancellationToken>()).Returns(deptB);

        var branchHandler = new GetTeamByIdQueryHandler(
            repo,
            _enc,
            _ids,
            _l,
            deptRepo,
            BranchACaller("teams.view"),
            _branchAResolver
        );
        var crossBranch = await branchHandler.Handle(
            new GetTeamByIdQuery(_enc.Encrypt(teamB.Id)),
            CancellationToken.None
        );

        var tenantlessHandler = new GetTeamByIdQueryHandler(
            repo,
            _enc,
            _ids,
            _l,
            deptRepo,
            FakeCurrentUser.Authenticated(),
            _branchAResolver
        );
        var tenantless = await tenantlessHandler.Handle(
            new GetTeamByIdQuery(_enc.Encrypt(teamB.Id)),
            CancellationToken.None
        );

        crossBranch.IsSuccess.Should().BeFalse();
        crossBranch.Error.Type.Should().Be(ErrorType.Forbidden);
        tenantless.IsSuccess.Should().BeFalse();
        tenantless.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(UpdateBranchCommandHandler),
        "Refuses updating an unauthorized branch or changing BusinessUnitId without tenant-wide scope"
    )]
    public async Task UpdateBranch_ShouldRefuse_UnauthorizedBranchAndBuTopologyChange()
    {
        var branchB = new Branch
        {
            Id = _forbiddenBranchId,
            TenantId = _tenantId,
            BusinessUnitId = Guid.NewGuid(),
            Name = "Branch B",
        };
        var branchA = new Branch
        {
            Id = _allowedBranchId,
            TenantId = _tenantId,
            BusinessUnitId = Guid.NewGuid(),
            Name = "Branch A",
        };
        var newBuId = Guid.NewGuid();
        var repo = Substitute.For<IBranchRepository>();
        repo.GetByIdAsync(branchB.Id, Arg.Any<CancellationToken>()).Returns(branchB);
        repo.GetByIdAsync(branchA.Id, Arg.Any<CancellationToken>()).Returns(branchA);

        var buRepo = Substitute.For<IBusinessUnitRepository>();
        buRepo
            .GetByIdAsync(newBuId, Arg.Any<CancellationToken>())
            .Returns(new BusinessUnit { Id = newBuId, TenantId = _tenantId });

        var handler = new UpdateBranchCommandHandler(
            repo,
            buRepo,
            _enc,
            Substitute.For<IOrganizationCoreUnitOfWork>(),
            _l,
            BranchACaller("branches.update"),
            _branchAResolver
        );

        var crossBranch = await handler.Handle(
            new UpdateBranchCommand(
                _enc.Encrypt(branchB.Id),
                "Rename B",
                _enc.Encrypt(branchB.BusinessUnitId),
                null
            ),
            CancellationToken.None
        );
        var reparentBu = await handler.Handle(
            new UpdateBranchCommand(
                _enc.Encrypt(branchA.Id),
                "Rename A",
                _enc.Encrypt(newBuId),
                null
            ),
            CancellationToken.None
        );

        crossBranch.IsSuccess.Should().BeFalse();
        crossBranch.Error.Type.Should().Be(ErrorType.Forbidden);
        reparentBu.IsSuccess.Should().BeFalse();
        reparentBu.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(DeleteBranchCommandHandler),
        "Refuses deleting a branch without tenant-wide operational scope"
    )]
    public async Task DeleteBranch_ShouldRefuse_WithoutTenantWideScope()
    {
        var branchA = new Branch
        {
            Id = _allowedBranchId,
            TenantId = _tenantId,
            Name = "Branch A",
        };
        var repo = Substitute.For<IBranchRepository>();
        repo.GetByIdAsync(branchA.Id, Arg.Any<CancellationToken>()).Returns(branchA);

        var handler = new DeleteBranchCommandHandler(
            repo,
            _enc,
            Substitute.For<IOrganizationCoreUnitOfWork>(),
            _l,
            BranchACaller("branches.delete"),
            _branchAResolver
        );

        var result = await handler.Handle(
            new DeleteBranchCommand(_enc.Encrypt(branchA.Id)),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        repo.DidNotReceive().Delete(Arg.Any<Branch>());
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(UpdateSiteCommandHandler),
        "Refuses modifying a site in an unauthorized branch or moving a site into an unauthorized branch"
    )]
    public async Task UpdateSite_ShouldRefuse_UnauthorizedCurrentOrTargetBranch()
    {
        var siteA = new Site
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            BranchId = _allowedBranchId,
            Name = "Site A",
        };
        var siteB = new Site
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            BranchId = _forbiddenBranchId,
            Name = "Site B",
        };
        var siteRepo = Substitute.For<ISiteRepository>();
        siteRepo.GetByIdAsync(siteA.Id, Arg.Any<CancellationToken>()).Returns(siteA);
        siteRepo.GetByIdAsync(siteB.Id, Arg.Any<CancellationToken>()).Returns(siteB);

        var branchRepo = Substitute.For<IBranchRepository>();
        branchRepo
            .GetByIdAsync(_forbiddenBranchId, Arg.Any<CancellationToken>())
            .Returns(
                new Branch
                {
                    Id = _forbiddenBranchId,
                    TenantId = _tenantId,
                    IsActive = true,
                }
            );

        var handler = new UpdateSiteCommandHandler(
            siteRepo,
            branchRepo,
            _enc,
            Substitute.For<IOrganizationCoreUnitOfWork>(),
            _l,
            BranchACaller("sites.update"),
            _branchAResolver
        );

        var crossCurrent = await handler.Handle(
            new UpdateSiteCommand(_enc.Encrypt(siteB.Id), "Rename B", null, null, null),
            CancellationToken.None
        );
        var crossTarget = await handler.Handle(
            new UpdateSiteCommand(
                _enc.Encrypt(siteA.Id),
                "Move A",
                _enc.Encrypt(_forbiddenBranchId),
                null,
                null
            ),
            CancellationToken.None
        );

        crossCurrent.IsSuccess.Should().BeFalse();
        crossCurrent.Error.Type.Should().Be(ErrorType.Forbidden);
        crossTarget.IsSuccess.Should().BeFalse();
        crossTarget.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(DeleteSiteCommandHandler),
        "Refuses deleting a site under an unauthorized branch"
    )]
    public async Task DeleteSite_ShouldRefuse_UnauthorizedBranch()
    {
        var siteB = new Site
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            BranchId = _forbiddenBranchId,
            Name = "Site B",
        };
        var repo = Substitute.For<ISiteRepository>();
        repo.GetByIdAsync(siteB.Id, Arg.Any<CancellationToken>()).Returns(siteB);

        var handler = new DeleteSiteCommandHandler(
            repo,
            _enc,
            Substitute.For<IOrganizationCoreUnitOfWork>(),
            _l,
            BranchACaller("sites.delete"),
            _branchAResolver
        );

        var result = await handler.Handle(
            new DeleteSiteCommand(_enc.Encrypt(siteB.Id)),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        repo.DidNotReceive().Delete(Arg.Any<Site>());
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(UpdateDepartmentCommandHandler),
        "Refuses modifying or moving a department across unauthorized branches"
    )]
    public async Task UpdateDepartment_ShouldRefuse_UnauthorizedBranch()
    {
        var deptB = new Department
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            BranchId = _forbiddenBranchId,
            Name = "Dept B",
        };
        var deptRepo = Substitute.For<IDepartmentRepository>();
        deptRepo.GetByIdAsync(deptB.Id, Arg.Any<CancellationToken>()).Returns(deptB);

        var handler = new UpdateDepartmentCommandHandler(
            deptRepo,
            Substitute.For<IBranchRepository>(),
            _enc,
            Substitute.For<IOrganizationCoreUnitOfWork>(),
            _l,
            BranchACaller("departments.update"),
            _branchAResolver
        );

        var result = await handler.Handle(
            new UpdateDepartmentCommand(
                _enc.Encrypt(deptB.Id),
                "Rename B",
                _enc.Encrypt(_allowedBranchId),
                null
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(DeleteDepartmentCommandHandler),
        "Refuses deleting a department under an unauthorized branch"
    )]
    public async Task DeleteDepartment_ShouldRefuse_UnauthorizedBranch()
    {
        var deptB = new Department
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            BranchId = _forbiddenBranchId,
            Name = "Dept B",
        };
        var repo = Substitute.For<IDepartmentRepository>();
        repo.GetByIdAsync(deptB.Id, Arg.Any<CancellationToken>()).Returns(deptB);

        var handler = new DeleteDepartmentCommandHandler(
            repo,
            _enc,
            Substitute.For<IOrganizationCoreUnitOfWork>(),
            _l,
            BranchACaller("departments.delete"),
            _branchAResolver
        );

        var result = await handler.Handle(
            new DeleteDepartmentCommand(_enc.Encrypt(deptB.Id)),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        repo.DidNotReceive().Delete(Arg.Any<Department>());
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(SetDepartmentStatusCommandHandler),
        "Refuses toggling status of a department under an unauthorized branch"
    )]
    public async Task SetDepartmentStatus_ShouldRefuse_UnauthorizedBranch()
    {
        var deptB = new Department
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            BranchId = _forbiddenBranchId,
            Name = "Dept B",
        };
        var repo = Substitute.For<IDepartmentRepository>();
        repo.GetByIdAsync(deptB.Id, Arg.Any<CancellationToken>()).Returns(deptB);

        var handler = new SetDepartmentStatusCommandHandler(
            repo,
            Substitute.For<IBranchRepository>(),
            _enc,
            Substitute.For<IOrganizationCoreUnitOfWork>(),
            _l,
            BranchACaller("departments.update"),
            _branchAResolver
        );

        var result = await handler.Handle(
            new SetDepartmentStatusCommand(_enc.Encrypt(deptB.Id), false),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(UpdateTeamCommandHandler),
        "Refuses updating or moving a team across departments in unauthorized branches"
    )]
    public async Task UpdateTeam_ShouldRefuse_UnauthorizedDepartmentBranch()
    {
        var deptA = new Department
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            BranchId = _allowedBranchId,
            Name = "Dept A",
        };
        var deptB = new Department
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            BranchId = _forbiddenBranchId,
            Name = "Dept B",
        };
        var teamA = new Team
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            DepartmentId = deptA.Id,
            Name = "Team A",
        };
        var teamB = new Team
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            DepartmentId = deptB.Id,
            Name = "Team B",
        };

        var teamRepo = Substitute.For<ITeamRepository>();
        teamRepo.GetByIdAsync(teamA.Id, Arg.Any<CancellationToken>()).Returns(teamA);
        teamRepo.GetByIdAsync(teamB.Id, Arg.Any<CancellationToken>()).Returns(teamB);
        var deptRepo = Substitute.For<IDepartmentRepository>();
        deptRepo.GetByIdAsync(deptA.Id, Arg.Any<CancellationToken>()).Returns(deptA);
        deptRepo.GetByIdAsync(deptB.Id, Arg.Any<CancellationToken>()).Returns(deptB);

        var handler = new UpdateTeamCommandHandler(
            teamRepo,
            deptRepo,
            _enc,
            Substitute.For<IOrganizationCoreUnitOfWork>(),
            _l,
            BranchACaller("teams.update"),
            _branchAResolver
        );

        var crossCurrent = await handler.Handle(
            new UpdateTeamCommand(_enc.Encrypt(teamB.Id), "Rename B", _enc.Encrypt(deptA.Id)),
            CancellationToken.None
        );
        var crossTarget = await handler.Handle(
            new UpdateTeamCommand(_enc.Encrypt(teamA.Id), "Move A", _enc.Encrypt(deptB.Id)),
            CancellationToken.None
        );

        crossCurrent.IsSuccess.Should().BeFalse();
        crossCurrent.Error.Type.Should().Be(ErrorType.Forbidden);
        crossTarget.IsSuccess.Should().BeFalse();
        crossTarget.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(DeleteTeamCommandHandler),
        "Refuses deleting a team under an unauthorized department branch"
    )]
    public async Task DeleteTeam_ShouldRefuse_UnauthorizedDepartmentBranch()
    {
        var deptB = new Department
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            BranchId = _forbiddenBranchId,
            Name = "Dept B",
        };
        var teamB = new Team
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            DepartmentId = deptB.Id,
            Name = "Team B",
        };

        var teamRepo = Substitute.For<ITeamRepository>();
        teamRepo.GetByIdAsync(teamB.Id, Arg.Any<CancellationToken>()).Returns(teamB);
        var deptRepo = Substitute.For<IDepartmentRepository>();
        deptRepo.GetByIdAsync(deptB.Id, Arg.Any<CancellationToken>()).Returns(deptB);

        var handler = new DeleteTeamCommandHandler(
            teamRepo,
            _enc,
            Substitute.For<IOrganizationCoreUnitOfWork>(),
            _l,
            BranchACaller("teams.delete"),
            deptRepo,
            _branchAResolver
        );

        var result = await handler.Handle(
            new DeleteTeamCommand(_enc.Encrypt(teamB.Id)),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        teamRepo.DidNotReceive().Delete(Arg.Any<Team>());
    }

    [Fact]
    public async Task CreateHandlers_RefuseBranchScopedCallersOnDisallowedBranchesOrTopologyCreation()
    {
        var buRepo = Substitute.For<IBusinessUnitRepository>();
        var bu = new BusinessUnit
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Name = "BU",
        };
        buRepo.GetByIdAsync(bu.Id, Arg.Any<CancellationToken>()).Returns(bu);

        var branchRepo = Substitute.For<IBranchRepository>();
        branchRepo
            .GetByIdAsync(_forbiddenBranchId, Arg.Any<CancellationToken>())
            .Returns(
                new Branch
                {
                    Id = _forbiddenBranchId,
                    TenantId = _tenantId,
                    IsActive = true,
                }
            );
        branchRepo.GetDistinctIdsAsync(Arg.Any<CancellationToken>()).Returns(Array.Empty<Guid>());

        var deptRepo = Substitute.For<IDepartmentRepository>();
        var deptB = new Department
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            BranchId = _forbiddenBranchId,
            IsActive = true,
        };
        deptRepo.GetByIdAsync(deptB.Id, Arg.Any<CancellationToken>()).Returns(deptB);

        var createBranch = new CreateBranchCommandHandler(
            branchRepo,
            buRepo,
            _enc,
            Substitute.For<IOrganizationCoreUnitOfWork>(),
            _l,
            BranchACaller("branches.create"),
            UnlimitedFeatures(),
            _branchAResolver
        );
        var branchRes = await createBranch.Handle(
            new CreateBranchCommand("New Branch", _enc.Encrypt(bu.Id), null),
            CancellationToken.None
        );

        var createSite = new CreateSiteCommandHandler(
            Substitute.For<ISiteRepository>(),
            branchRepo,
            buRepo,
            Substitute.For<ILegalEntityRepository>(),
            _enc,
            Substitute.For<IOrganizationCoreUnitOfWork>(),
            _l,
            BranchACaller("sites.create"),
            _branchAResolver,
            UnlimitedFeatures()
        );
        var siteExplicitRes = await createSite.Handle(
            new CreateSiteCommand("Site B", _enc.Encrypt(_forbiddenBranchId), null, null),
            CancellationToken.None
        );
        var siteDefaultRes = await createSite.Handle(
            new CreateSiteCommand("Default Site", "default", null, null),
            CancellationToken.None
        );

        var createDept = new CreateDepartmentCommandHandler(
            deptRepo,
            branchRepo,
            _enc,
            Substitute.For<IOrganizationCoreUnitOfWork>(),
            _l,
            BranchACaller("departments.create"),
            UnlimitedFeatures(),
            _branchAResolver
        );
        var deptRes = await createDept.Handle(
            new CreateDepartmentCommand("Dept", _enc.Encrypt(_forbiddenBranchId), null),
            CancellationToken.None
        );

        var createTeam = new CreateTeamCommandHandler(
            Substitute.For<ITeamRepository>(),
            deptRepo,
            _enc,
            Substitute.For<IOrganizationCoreUnitOfWork>(),
            _l,
            BranchACaller("teams.create"),
            UnlimitedFeatures(),
            _branchAResolver
        );
        var teamRes = await createTeam.Handle(
            new CreateTeamCommand("Team", _enc.Encrypt(deptB.Id)),
            CancellationToken.None
        );

        branchRes.IsSuccess.Should().BeFalse();
        branchRes.Error.Type.Should().Be(ErrorType.Forbidden);
        siteExplicitRes.IsSuccess.Should().BeFalse();
        siteExplicitRes.Error.Type.Should().Be(ErrorType.Forbidden);
        siteDefaultRes.IsSuccess.Should().BeFalse();
        siteDefaultRes.Error.Type.Should().Be(ErrorType.Forbidden);
        deptRes.IsSuccess.Should().BeFalse();
        deptRes.Error.Type.Should().Be(ErrorType.Forbidden);
        teamRes.IsSuccess.Should().BeFalse();
        teamRes.Error.Type.Should().Be(ErrorType.Forbidden);
    }
}
