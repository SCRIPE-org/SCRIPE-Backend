using AstraFlow.Assertions;
using AstraFlow.Mapper;
using AstraFlow.Testing;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Application.Services;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using OrganizationCore.Application.Abstractions;
using OrganizationCore.Application.Commands;
using OrganizationCore.Application.Queries;
using OrganizationCore.Application.Services;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;
using OrganizationCore.Infrastructure.Persistence;
using OrganizationCore.Infrastructure.Persistence.Repositories;
using OrganizationCore.Infrastructure.Services;
using Xunit;

namespace OrganizationCore.Application.Tests.Security;

/// <summary>
/// Regression tests proving fail-closed operational branch scope, explicit parent-tenant
/// boundaries, IRlsElevationScope usage, active-site verification, and SiteSummary.BranchId
/// contract parity across OrganizationCore handlers, lookup providers, existence checks, and readers.
/// </summary>
public sealed class OrganizationCoreOperationalScopeNegativeTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _otherTenantId = Guid.NewGuid();
    private readonly Guid _branchA = Guid.NewGuid();
    private readonly Guid _branchB = Guid.NewGuid();
    private readonly IIdEncryptionService _enc = Substitute.For<IIdEncryptionService>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IOperationalScopeAccessResolver _branchAResolver =
        Substitute.For<IOperationalScopeAccessResolver>();

    public OrganizationCoreOperationalScopeNegativeTests()
    {
        _enc.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
        _enc.TryDecrypt(Arg.Any<string>())
            .Returns(ci =>
            {
                var raw = ci.Arg<string>();
                return
                    !string.IsNullOrWhiteSpace(raw)
                    && raw.StartsWith("enc-", StringComparison.Ordinal)
                    && Guid.TryParse(raw[4..], out var parsed)
                    ? parsed
                    : null;
            });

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
                _branchA,
                OrganizationBranchScopeHelper.BranchOverridePermission,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _branchAResolver
            .CanAccessBranchAsync(
                _tenantId,
                _branchB,
                OrganizationBranchScopeHelper.BranchOverridePermission,
                Arg.Any<CancellationToken>()
            )
            .Returns(false);
        _branchAResolver
            .GetAccessibleBranchIdsAsync(
                _tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                OrganizationBranchScopeHelper.BranchOverridePermission,
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.Arg<IReadOnlyCollection<Guid>>().Contains(_branchA)
                    ? new[] { _branchA }
                    : Array.Empty<Guid>()
            );
    }

    private ICurrentUser BranchACaller(
        bool isSystemProtected = false,
        bool isPat = false,
        bool rawOverridePermission = false
    )
    {
        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns(_tenantId);
        user.EffectiveTenantId.Returns(_tenantId);
        user.IsAuthenticated.Returns(true);
        user.IsSystemProtectedAdmin.Returns(isSystemProtected);
        user.IsPersonalAccessToken.Returns(isPat);
        user.HasPermission(OrganizationBranchScopeHelper.BranchOverridePermission)
            .Returns(rawOverridePermission);
        user.CanAccessTenant(Arg.Any<Guid>()).Returns(ci => ci.Arg<Guid>() == _tenantId);
        return user;
    }

    private static SqlServerOrganizationCoreDbContext CreateContext(ICurrentUser currentUser)
    {
        var options = new DbContextOptionsBuilder<SqlServerOrganizationCoreDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new SqlServerOrganizationCoreDbContext(options, new DatabaseOptions(), currentUser);
    }

    [Fact]
    public async Task BranchScopeHelper_FailsClosed_ForPatRawOverrideAndSwitchedTenant()
    {
        var rawPermCaller = BranchACaller(rawOverridePermission: true);
        var protectedPat = BranchACaller(isSystemProtected: true, isPat: true);

        OrganizationBranchScopeHelper.IsInteractiveSystemAdmin(protectedPat).Should().BeFalse();
        (
            await OrganizationBranchScopeHelper.HasTenantWideScopeAsync(
                _branchAResolver,
                rawPermCaller,
                default
            )
        )
            .Should()
            .BeFalse();
        (await OrganizationBranchScopeHelper.HasTenantWideScopeAsync(null, rawPermCaller, default))
            .Should()
            .BeFalse();
        (
            await OrganizationBranchScopeHelper.CanAccessBranchAsync(
                _branchAResolver,
                rawPermCaller,
                Guid.Empty,
                default
            )
        )
            .Should()
            .BeFalse();
        (
            await OrganizationBranchScopeHelper.CanAccessBranchAsync(
                null,
                rawPermCaller,
                _branchA,
                default
            )
        )
            .Should()
            .BeFalse();

        var switchedResolver = Substitute.For<IOperationalScopeAccessResolver>();
        switchedResolver
            .HasTenantWideScopeAsync(
                _tenantId,
                OrganizationBranchScopeHelper.BranchOverridePermission,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        switchedResolver
            .HasTenantWideScopeAsync(
                _otherTenantId,
                OrganizationBranchScopeHelper.BranchOverridePermission,
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var switchedUser = Substitute.For<ICurrentUser>();
        switchedUser.TenantId.Returns(_tenantId);
        switchedUser.EffectiveTenantId.Returns(_otherTenantId);
        switchedUser.IsAuthenticated.Returns(true);
        switchedUser
            .CanAccessTenant(Arg.Any<Guid>())
            .Returns(ci => ci.Arg<Guid>() == _tenantId || ci.Arg<Guid>() == _otherTenantId);

        (
            await OrganizationBranchScopeHelper.HasTenantWideScopeAsync(
                switchedResolver,
                switchedUser,
                default
            )
        )
            .Should()
            .BeFalse();

        var onlyForbidden = await OrganizationBranchScopeHelper.ResolveListBranchFilterAsync(
            _branchAResolver,
            rawPermCaller,
            _ => Task.FromResult<IReadOnlyList<Guid>?>(new[] { _branchB }),
            default
        );
        onlyForbidden.ShortCircuitEmpty.Should().BeTrue();

        var onlyAllowed = await OrganizationBranchScopeHelper.ResolveListBranchFilterAsync(
            _branchAResolver,
            rawPermCaller,
            _ => Task.FromResult<IReadOnlyList<Guid>?>(new[] { _branchA }),
            default
        );
        onlyAllowed.ShortCircuitEmpty.Should().BeFalse();
        onlyAllowed.AllowedBranchIds.Should().BeEquivalentTo([_branchA]);
    }

    [Fact]
    public async Task CreateSite_DefaultBranchFallback_EnforcesFailClosedScopedRulesAndMaxBranchesQuota()
    {
        var siteRepo = Substitute.For<ISiteRepository>();
        var branchRepo = Substitute.For<IBranchRepository>();
        var buRepo = Substitute.For<IBusinessUnitRepository>();
        var leRepo = Substitute.For<ILegalEntityRepository>();
        var uow = Substitute.For<IOrganizationCoreUnitOfWork>();

        // 1. Branch-scoped caller with 2 branches (only A accessible) resolves existing BranchA without auto-create
        branchRepo
            .GetDistinctIdsAsync(Arg.Any<CancellationToken>())
            .Returns(new[] { _branchA, _branchB });
        var scopedHandler = new CreateSiteCommandHandler(
            siteRepo,
            branchRepo,
            buRepo,
            leRepo,
            _enc,
            uow,
            _l,
            BranchACaller(),
            _branchAResolver
        );
        var singleMatch = await scopedHandler.Handle(
            new CreateSiteCommand("Site A", "default", null, null),
            default
        );
        singleMatch.IsSuccess.Should().BeTrue();
        await branchRepo.DidNotReceive().AddAsync(Arg.Any<Branch>(), Arg.Any<CancellationToken>());

        // 2. Branch-scoped caller with 2 accessible branches fails closed as ambiguous
        var multiResolver = Substitute.For<IOperationalScopeAccessResolver>();
        multiResolver
            .HasTenantWideScopeAsync(_tenantId, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(false);
        multiResolver
            .GetAccessibleBranchIdsAsync(
                _tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new[] { _branchA, _branchB });
        var multiHandler = new CreateSiteCommandHandler(
            siteRepo,
            branchRepo,
            buRepo,
            leRepo,
            _enc,
            uow,
            _l,
            BranchACaller(),
            multiResolver
        );
        var ambiguous = await multiHandler.Handle(
            new CreateSiteCommand("Site Ambig", null, null, null),
            default
        );
        ambiguous.IsSuccess.Should().BeFalse();
        ambiguous.Error.Code.Should().Be(ErrorCodes.ValidationFailed);

        // 3. Tenant-wide caller on empty tenant with Branches.MaxPerTenant == 0 hits quota validation
        var emptyBranchRepo = Substitute.For<IBranchRepository>();
        emptyBranchRepo
            .GetPagedAsync(1, 1, null, Arg.Any<CancellationToken>())
            .Returns((Array.Empty<Branch>(), 0));
        emptyBranchRepo
            .CountAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<Branch, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(0);

        var tenantWideResolver = Substitute.For<IOperationalScopeAccessResolver>();
        tenantWideResolver
            .HasTenantWideScopeAsync(_tenantId, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var zeroQuota = Substitute.For<IFeatureChecker>();
        zeroQuota
            .GetLimitAsync(
                _tenantId,
                "OrganizationCore.Branches.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(0);

        var blockedBootstrap = new CreateSiteCommandHandler(
            siteRepo,
            emptyBranchRepo,
            buRepo,
            leRepo,
            _enc,
            uow,
            _l,
            BranchACaller(),
            tenantWideResolver,
            zeroQuota
        );
        var quotaRes = await blockedBootstrap.Handle(
            new CreateSiteCommand("Bootstrap Site", "default", null, null),
            default
        );
        quotaRes.IsSuccess.Should().BeFalse();
        quotaRes.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await emptyBranchRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<Branch>(), Arg.Any<CancellationToken>());

        // 4. Tenant-wide caller on empty tenant with unlimited quota bootstraps LegalEntity -> BusinessUnit -> Branch + Site
        var unlimitedQuota = Substitute.For<IFeatureChecker>();
        unlimitedQuota
            .GetLimitAsync(
                _tenantId,
                "OrganizationCore.Branches.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(-1);
        leRepo
            .GetPagedAsync(1, 1, null, Arg.Any<CancellationToken>())
            .Returns((Array.Empty<LegalEntity>(), 0));
        buRepo
            .GetPagedAsync(1, 1, null, Arg.Any<CancellationToken>())
            .Returns((Array.Empty<BusinessUnit>(), 0));

        var okBootstrap = new CreateSiteCommandHandler(
            siteRepo,
            emptyBranchRepo,
            buRepo,
            leRepo,
            _enc,
            uow,
            _l,
            BranchACaller(),
            tenantWideResolver,
            unlimitedQuota
        );
        var okRes = await okBootstrap.Handle(
            new CreateSiteCommand("Bootstrap Site", "default", null, null),
            default
        );
        okRes.IsSuccess.Should().BeTrue();
        await emptyBranchRepo.Received(1).AddAsync(Arg.Any<Branch>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task QueriesAndLookupProviders_EnforceRealDbBranchFiltering_AndBlockPatDepartmentBypass()
    {
        var caller = BranchACaller();
        await using var ctx = CreateContext(caller);
        var bu = new BusinessUnit
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            LegalEntityId = Guid.NewGuid(),
            Name = "BU",
        };
        var bA = new Branch
        {
            Id = _branchA,
            TenantId = _tenantId,
            BusinessUnitId = bu.Id,
            Name = "Branch A",
            IsActive = true,
        };
        var bB = new Branch
        {
            Id = _branchB,
            TenantId = _tenantId,
            BusinessUnitId = bu.Id,
            Name = "Branch B",
            IsActive = true,
        };
        var sA = new Site
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            BranchId = _branchA,
            Name = "Site A",
            IsActive = true,
        };
        var sB = new Site
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            BranchId = _branchB,
            Name = "Site B",
            IsActive = true,
        };
        var dA = new Department
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            BranchId = _branchA,
            Name = "Dept A",
            Code = "DA",
            IsActive = true,
        };
        var dB = new Department
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            BranchId = _branchB,
            Name = "Dept B",
            Code = "DB",
            IsActive = true,
        };
        var tA = new Team
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            DepartmentId = dA.Id,
            Name = "Team A",
            IsActive = true,
        };
        var tB = new Team
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            DepartmentId = dB.Id,
            Name = "Team B",
            IsActive = true,
        };
        ctx.BusinessUnits.Add(bu);
        ctx.Branches.AddRange(bA, bB);
        ctx.Sites.AddRange(sA, sB);
        ctx.Departments.AddRange(dA, dB);
        ctx.Teams.AddRange(tA, tB);
        await ctx.SaveChangesAsync();

        var ids = new SecureIdMapper(new TestSecureIdCodec());
        var branches = await new GetBranchesQueryHandler(
            new BranchRepository(ctx),
            ids,
            null,
            caller,
            _branchAResolver
        ).Handle(new GetBranchesQuery(1, 20), default);
        var sites = await new GetSitesQueryHandler(
            new SiteRepository(ctx),
            ids,
            null,
            caller,
            _branchAResolver
        ).Handle(new GetSitesQuery(1, 20), default);
        var depts = await new GetDepartmentsQueryHandler(
            new DepartmentRepository(ctx),
            ids,
            _enc,
            _l,
            null,
            caller,
            _branchAResolver
        ).Handle(new GetDepartmentsQuery(1, 20), default);
        var teams = await new GetTeamsQueryHandler(
            new TeamRepository(ctx),
            ids,
            null,
            caller,
            _branchAResolver
        ).Handle(new GetTeamsQuery(1, 20), default);

        branches.Value.TotalCount.Should().Be(1);
        branches.Value.Items.Should().ContainSingle().Which.Name.Should().Be("Branch A");
        sites.Value.TotalCount.Should().Be(1);
        sites.Value.Items.Should().ContainSingle().Which.Name.Should().Be("Site A");
        depts.Value.TotalCount.Should().Be(1);
        depts.Value.Items.Should().ContainSingle().Which.Name.Should().Be("Dept A");
        teams.Value.TotalCount.Should().Be(1);
        teams.Value.Items.Should().ContainSingle().Which.Name.Should().Be("Team A");

        // PAT with IsSystemProtectedAdmin cannot bypass explicit branch restriction or by-id detail guard
        var protectedPat = BranchACaller(isSystemProtected: true, isPat: true);
        var patListForbidden = await new GetDepartmentsQueryHandler(
            new DepartmentRepository(ctx),
            ids,
            _enc,
            _l,
            null,
            protectedPat,
            _branchAResolver
        ).Handle(new GetDepartmentsQuery(1, 20, BranchId: _enc.Encrypt(_branchB)), default);
        var patByIdForbidden = await new GetDepartmentByIdQueryHandler(
            new DepartmentRepository(ctx),
            _enc,
            ids,
            _l,
            protectedPat,
            _branchAResolver
        ).Handle(new GetDepartmentByIdQuery(_enc.Encrypt(dB.Id)), default);

        patListForbidden.IsSuccess.Should().BeFalse();
        patListForbidden.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
        patByIdForbidden.IsSuccess.Should().BeFalse();
        patByIdForbidden.Error.Type.Should().Be(ErrorType.Forbidden);

        // Lookup providers filter BranchB / TeamB before counts and ResolveAsync
        var fls = Substitute.For<IRestrictedFieldsResolver>();
        fls.GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        var scope = EntityLookupScope.ForTenants([_tenantId]);

        var branchLookup = new OrganizationBranchLookupProvider(
            new BranchRepository(ctx),
            fls,
            caller,
            _branchAResolver
        );
        var branchPage = await branchLookup.SearchAsync(
            new EntityLookupRequest("organization.branch", null, 1, 20),
            scope,
            default
        );
        branchPage.TotalCount.Should().Be(1);
        branchPage.Items.Should().ContainSingle().Which.Item.Id.Should().Be(_branchA);
        (await branchLookup.ResolveAsync("organization.branch", _branchA, scope, default))
            .Should()
            .NotBeNull();
        (await branchLookup.ResolveAsync("organization.branch", _branchB, scope, default))
            .Should()
            .BeNull();

        var teamLookup = new OrganizationTeamLookupProvider(
            new TeamRepository(ctx),
            fls,
            caller,
            _branchAResolver,
            new DepartmentRepository(ctx)
        );
        var teamPage = await teamLookup.SearchAsync(
            new EntityLookupRequest("organization.team", null, 1, 20),
            scope,
            default
        );
        teamPage.TotalCount.Should().Be(1);
        teamPage.Items.Should().ContainSingle().Which.Item.Id.Should().Be(tA.Id);
        (await teamLookup.ResolveAsync("organization.team", tA.Id, scope, default))
            .Should()
            .NotBeNull();
        (await teamLookup.ResolveAsync("organization.team", tB.Id, scope, default))
            .Should()
            .BeNull();
    }

    [Fact]
    public async Task EntityExistenceChecker_EnforcesAllSixKeysSingleAndBatch()
    {
        var le = new LegalEntity { Id = Guid.NewGuid(), TenantId = _tenantId };
        var foreignLe = new LegalEntity { Id = Guid.NewGuid(), TenantId = _otherTenantId };
        var bu = new BusinessUnit
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            LegalEntityId = le.Id,
        };
        var foreignBu = new BusinessUnit
        {
            Id = Guid.NewGuid(),
            TenantId = _otherTenantId,
            LegalEntityId = foreignLe.Id,
        };
        var bA = new Branch
        {
            Id = _branchA,
            TenantId = _tenantId,
            BusinessUnitId = bu.Id,
        };
        var bB = new Branch
        {
            Id = _branchB,
            TenantId = _tenantId,
            BusinessUnitId = bu.Id,
        };
        var sA = new Site
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            BranchId = _branchA,
        };
        var sB = new Site
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            BranchId = _branchB,
        };
        var dA = new Department
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            BranchId = _branchA,
        };
        var dB = new Department
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            BranchId = _branchB,
        };
        var tA = new Team
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            DepartmentId = dA.Id,
        };
        var tB = new Team
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            DepartmentId = dB.Id,
        };

        var leRepo = Substitute.For<ILegalEntityRepository>();
        leRepo.GetByIdAsync(le.Id, Arg.Any<CancellationToken>()).Returns(le);
        leRepo.GetByIdAsync(foreignLe.Id, Arg.Any<CancellationToken>()).Returns(foreignLe);
        leRepo
            .FindAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<LegalEntity, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new[] { le, foreignLe });

        var buRepo = Substitute.For<IBusinessUnitRepository>();
        buRepo.GetByIdAsync(bu.Id, Arg.Any<CancellationToken>()).Returns(bu);
        buRepo.GetByIdAsync(foreignBu.Id, Arg.Any<CancellationToken>()).Returns(foreignBu);
        buRepo
            .FindAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<BusinessUnit, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new[] { bu, foreignBu });

        var branchRepo = Substitute.For<IBranchRepository>();
        branchRepo.GetByIdAsync(bA.Id, Arg.Any<CancellationToken>()).Returns(bA);
        branchRepo.GetByIdAsync(bB.Id, Arg.Any<CancellationToken>()).Returns(bB);
        branchRepo
            .FindAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<Branch, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new[] { bA, bB });

        var siteRepo = Substitute.For<ISiteRepository>();
        siteRepo.GetByIdAsync(sA.Id, Arg.Any<CancellationToken>()).Returns(sA);
        siteRepo.GetByIdAsync(sB.Id, Arg.Any<CancellationToken>()).Returns(sB);
        siteRepo
            .FindAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<Site, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new[] { sA, sB });

        var deptRepo = Substitute.For<IDepartmentRepository>();
        deptRepo.GetByIdAsync(dA.Id, Arg.Any<CancellationToken>()).Returns(dA);
        deptRepo.GetByIdAsync(dB.Id, Arg.Any<CancellationToken>()).Returns(dB);
        deptRepo
            .FindAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<Department, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new[] { dA, dB });
        deptRepo
            .GetByIdsAsync(_tenantId, Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new[] { dA, dB });

        var teamRepo = Substitute.For<ITeamRepository>();
        teamRepo.GetByIdAsync(tA.Id, Arg.Any<CancellationToken>()).Returns(tA);
        teamRepo.GetByIdAsync(tB.Id, Arg.Any<CancellationToken>()).Returns(tB);
        teamRepo
            .FindAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<Team, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new[] { tA, tB });

        var checker = new OrganizationCoreEntityExistenceChecker(
            leRepo,
            buRepo,
            branchRepo,
            siteRepo,
            deptRepo,
            teamRepo,
            BranchACaller(),
            _branchAResolver
        );

        (await checker.ExistsAsync("organization.legal-entity", le.Id, _tenantId))
            .Should()
            .BeTrue();
        (await checker.ExistsAsync("organization.legal-entity", foreignLe.Id, _tenantId))
            .Should()
            .BeFalse();
        (await checker.ExistsAsync("organization.business-unit", bu.Id, _tenantId))
            .Should()
            .BeTrue();
        (await checker.ExistsAsync("organization.business-unit", foreignBu.Id, _tenantId))
            .Should()
            .BeFalse();
        (await checker.ExistsAsync("organization.branch", bA.Id, _tenantId)).Should().BeTrue();
        (await checker.ExistsAsync("organization.branch", bB.Id, _tenantId)).Should().BeFalse();
        (await checker.ExistsAsync("organization.site", sA.Id, _tenantId)).Should().BeTrue();
        (await checker.ExistsAsync("organization.site", sB.Id, _tenantId)).Should().BeFalse();
        (await checker.ExistsAsync("organization.department", dA.Id, _tenantId)).Should().BeTrue();
        (await checker.ExistsAsync("organization.department", dB.Id, _tenantId)).Should().BeFalse();
        (await checker.ExistsAsync("organization.team", tA.Id, _tenantId)).Should().BeTrue();
        (await checker.ExistsAsync("organization.team", tB.Id, _tenantId)).Should().BeFalse();

        (
            await checker.ExistsBatchAsync(
                "organization.legal-entity",
                [le.Id, foreignLe.Id],
                _tenantId
            )
        )
            .Should()
            .BeEquivalentTo([le.Id]);
        (
            await checker.ExistsBatchAsync(
                "organization.business-unit",
                [bu.Id, foreignBu.Id],
                _tenantId
            )
        )
            .Should()
            .BeEquivalentTo([bu.Id]);
        (await checker.ExistsBatchAsync("organization.branch", [bA.Id, bB.Id], _tenantId))
            .Should()
            .BeEquivalentTo([bA.Id]);
        (await checker.ExistsBatchAsync("organization.site", [sA.Id, sB.Id], _tenantId))
            .Should()
            .BeEquivalentTo([sA.Id]);
        (await checker.ExistsBatchAsync("organization.department", [dA.Id, dB.Id], _tenantId))
            .Should()
            .BeEquivalentTo([dA.Id]);
        (await checker.ExistsBatchAsync("organization.team", [tA.Id, tB.Id], _tenantId))
            .Should()
            .BeEquivalentTo([tA.Id]);

        // Fail closed when currentUser or scopeAccessResolver is absent
        var unconfiguredChecker = new OrganizationCoreEntityExistenceChecker(
            leRepo,
            buRepo,
            branchRepo,
            siteRepo,
            deptRepo,
            teamRepo
        );
        (await unconfiguredChecker.ExistsAsync("organization.branch", bA.Id, _tenantId))
            .Should()
            .BeFalse();
        (await unconfiguredChecker.ExistsBatchAsync("organization.branch", [bA.Id], _tenantId))
            .Should()
            .BeEmpty();
    }

    [Fact]
    public async Task OwnershipVerifiers_AndSiteReader_EnforceRlsElevationIsActiveAndBranchIdParity()
    {
        var caller = BranchACaller();
        await using var ctx = CreateContext(caller);
        var activeBranch = new Branch
        {
            Id = _branchA,
            TenantId = _tenantId,
            BusinessUnitId = Guid.NewGuid(),
            Name = "Active",
            IsActive = true,
        };
        var inactiveSite = new Site
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            BranchId = _branchA,
            Name = "Inactive",
            IsActive = false,
        };
        var activeSite = new Site
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            BranchId = _branchA,
            Name = "Active Site",
            TimeZone = "Africa/Cairo",
            IsActive = true,
        };
        ctx.Branches.Add(activeBranch);
        ctx.Sites.AddRange(inactiveSite, activeSite);
        await ctx.SaveChangesAsync();

        var rlsScope = Substitute.For<IRlsElevationScope>();
        var branchVerifier = new OrganizationBranchOwnershipVerifier(ctx, rlsScope);
        var branchOwned = await branchVerifier.VerifyAsync(_tenantId, "Branch", activeBranch.Id);
        branchOwned!.BelongsToTenant.Should().BeTrue();
        branchOwned.TargetCoordinates.Should().BeNull();
        rlsScope
            .Received(1)
            .Begin(
                RlsElevationReason.IdentityResolution,
                "OrganizationBranchOwnershipVerifier.Verify"
            );

        var siteVerifier = new SiteOperationalScopeOwnershipVerifier(ctx, rlsScope);
        (await siteVerifier.VerifyAsync(_tenantId, "Site", inactiveSite.Id))!
            .BelongsToTenant.Should()
            .BeFalse();
        var siteOwned = await siteVerifier.VerifyAsync(_tenantId, "Site", activeSite.Id);
        siteOwned!.BelongsToTenant.Should().BeTrue();
        siteOwned
            .TargetCoordinates.Should()
            .Be(new OperationalScopeTarget(activeSite.Id, Guid.Empty, Guid.Empty));

        var reader = new SiteReader(new SiteRepository(ctx));
        var single = await reader.GetByIdAsync(_tenantId, activeSite.Id);
        var batch = await reader.GetByIdsAsync(_tenantId, [activeSite.Id]);
        single.IsSuccess.Should().BeTrue();
        single.Value.BranchId.Should().Be(_branchA);
        batch.Should().ContainSingle();
        batch[0].IsSuccess.Should().BeTrue();
        batch[0].Value.BranchId.Should().Be(_branchA);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ParentTenantOwnershipGuards_RejectCrossTenantAndNullTenantParents(
        bool isNullTenant
    )
    {
        var foreignTenant = isNullTenant ? (Guid?)null : _otherTenantId;
        var caller = BranchACaller();
        var tenantWideResolver = Substitute.For<IOperationalScopeAccessResolver>();
        tenantWideResolver
            .HasTenantWideScopeAsync(_tenantId, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(true);
        tenantWideResolver
            .CanAccessBranchAsync(
                _tenantId,
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var features = Substitute.For<IFeatureChecker>();
        features
            .IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);
        features
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);

        var foreignLe = new LegalEntity
        {
            Id = Guid.NewGuid(),
            TenantId = foreignTenant,
            IsActive = true,
        };
        var foreignBu = new BusinessUnit
        {
            Id = Guid.NewGuid(),
            TenantId = foreignTenant,
            LegalEntityId = foreignLe.Id,
            IsActive = true,
        };
        var foreignBranch = new Branch
        {
            Id = Guid.NewGuid(),
            TenantId = foreignTenant,
            BusinessUnitId = foreignBu.Id,
            IsActive = true,
        };
        var foreignDept = new Department
        {
            Id = Guid.NewGuid(),
            TenantId = foreignTenant,
            BranchId = _branchA,
            IsActive = true,
        };

        var leRepo = Substitute.For<ILegalEntityRepository>();
        leRepo.GetByIdAsync(foreignLe.Id, Arg.Any<CancellationToken>()).Returns(foreignLe);
        var buRepo = Substitute.For<IBusinessUnitRepository>();
        buRepo.GetByIdAsync(foreignBu.Id, Arg.Any<CancellationToken>()).Returns(foreignBu);
        var branchRepo = Substitute.For<IBranchRepository>();
        branchRepo
            .GetByIdAsync(foreignBranch.Id, Arg.Any<CancellationToken>())
            .Returns(foreignBranch);
        var deptRepo = Substitute.For<IDepartmentRepository>();
        deptRepo.GetByIdAsync(foreignDept.Id, Arg.Any<CancellationToken>()).Returns(foreignDept);
        var uow = Substitute.For<IOrganizationCoreUnitOfWork>();

        var createBu = await new CreateBusinessUnitCommandHandler(
            buRepo,
            leRepo,
            _enc,
            uow,
            _l,
            caller
        ).Handle(new CreateBusinessUnitCommand("BU", _enc.Encrypt(foreignLe.Id), null), default);
        var createBranch = await new CreateBranchCommandHandler(
            branchRepo,
            buRepo,
            _enc,
            uow,
            _l,
            caller,
            features,
            tenantWideResolver
        ).Handle(new CreateBranchCommand("Branch", _enc.Encrypt(foreignBu.Id), null), default);
        var createSite = await new CreateSiteCommandHandler(
            Substitute.For<ISiteRepository>(),
            branchRepo,
            buRepo,
            leRepo,
            _enc,
            uow,
            _l,
            caller,
            tenantWideResolver,
            features
        ).Handle(
            new CreateSiteCommand("Site", _enc.Encrypt(foreignBranch.Id), null, null),
            default
        );
        var createTeam = await new CreateTeamCommandHandler(
            Substitute.For<ITeamRepository>(),
            deptRepo,
            _enc,
            uow,
            _l,
            caller,
            features,
            tenantWideResolver
        ).Handle(new CreateTeamCommand("Team", _enc.Encrypt(foreignDept.Id)), default);

        createBu.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
        createBranch.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
        createSite.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
        createTeam.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }
}
