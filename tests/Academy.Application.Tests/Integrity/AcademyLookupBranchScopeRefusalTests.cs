using System.Linq.Expressions;
using Academy.Application.Abstractions;
using Academy.Application.Search;
using Academy.Domain.Entities;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Search;
using Core.Domain.Primitives;
using NSubstitute;

namespace Academy.Application.Tests.Integrity;

/// <summary>
/// ORG-NART-07 regression tests proving <see cref="AcademyEntityLookupProvider"/> refuses null/empty
/// <c>BranchId</c> rows whenever the caller lacks tenant-wide scope, even when only null/empty
/// branch rows match, across both search and natural-key batch resolve.
/// </summary>
public sealed class AcademyLookupBranchScopeRefusalTests
{
    [Fact]
    public async Task SearchAndResolve_BranchRestrictedCaller_WithOnlyNullEmptyOrForeignBranchRows_ShouldRefuseAll()
    {
        var tenantId = Guid.NewGuid();
        var allowedBranchId = Guid.NewGuid();
        var foreignBranchId = Guid.NewGuid();

        var nullBranchAthlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PrimaryBranchId = null,
            MembershipNumber = "ATH-NULL",
            FirstNameEn = "Tariq",
            LastNameEn = "Unassigned",
            Status = "Active",
        };
        var emptyBranchAthlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PrimaryBranchId = Guid.Empty,
            MembershipNumber = "ATH-EMPTY",
            FirstNameEn = "Tariq",
            LastNameEn = "EmptyBranch",
            Status = "Active",
        };
        var foreignBranchAthlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PrimaryBranchId = foreignBranchId,
            MembershipNumber = "ATH-OTHER",
            FirstNameEn = "Tariq",
            LastNameEn = "Foreign",
            Status = "Active",
        };

        var scopeResolver = CreateBranchRestrictedResolver(
            tenantId,
            allowedBranchId,
            hasTenantWide: false
        );
        var provider = CreateProvider(
            athletes: [nullBranchAthlete, emptyBranchAthlete, foreignBranchAthlete],
            scopeResolver: scopeResolver
        );

        var scope = EntityLookupScope.ForTenants([tenantId]);
        var searchResult = await provider.SearchAsync(
            new EntityLookupRequest("academy.athlete", "Tariq", 1, 20),
            scope,
            CancellationToken.None
        );
        searchResult.Items.Should().BeEmpty();

        var resolvedByNullId = await provider.ResolveAsync(
            "academy.athlete",
            nullBranchAthlete.Id,
            scope,
            CancellationToken.None
        );
        resolvedByNullId.Should().BeNull();

        var resolvedNatural = await provider.ResolveByNaturalKeysBatchAsync(
            "academy.athlete",
            ["ATH-NULL", "ATH-EMPTY", "ATH-OTHER"],
            scope,
            CancellationToken.None
        );
        resolvedNatural.Should().BeEmpty();
    }

    [Fact]
    public async Task SearchAndResolve_BranchRestrictedCaller_WithAllowedBranch_ShouldReturnOnlyAllowedBranchAndRefuseNullBranch()
    {
        var tenantId = Guid.NewGuid();
        var allowedBranchId = Guid.NewGuid();
        var deniedBranchId = Guid.NewGuid();

        var allowedAthlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PrimaryBranchId = allowedBranchId,
            MembershipNumber = "ATH-101",
            FirstNameEn = "Karim",
            LastNameEn = "Allowed",
            Status = "Active",
        };
        var nullBranchAthlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PrimaryBranchId = null,
            MembershipNumber = "ATH-102",
            FirstNameEn = "Karim",
            LastNameEn = "NullBranch",
            Status = "Active",
        };
        var deniedAthlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PrimaryBranchId = deniedBranchId,
            MembershipNumber = "ATH-103",
            FirstNameEn = "Karim",
            LastNameEn = "Denied",
            Status = "Active",
        };

        var scopeResolver = CreateBranchRestrictedResolver(
            tenantId,
            allowedBranchId,
            hasTenantWide: false
        );
        var provider = CreateProvider(
            athletes: [allowedAthlete, nullBranchAthlete, deniedAthlete],
            scopeResolver: scopeResolver
        );

        var scope = EntityLookupScope.ForTenants([tenantId]);
        var search = await provider.SearchAsync(
            new EntityLookupRequest("academy.athlete", "Karim", 1, 20),
            scope,
            CancellationToken.None
        );
        var row = Assert.Single(search.Items);
        row.Item.Id.Should().Be(allowedAthlete.Id);

        var resolvedAllowed = await provider.ResolveAsync(
            "academy.athlete",
            allowedAthlete.Id,
            scope,
            CancellationToken.None
        );
        resolvedAllowed.Should().NotBeNull();
        var resolvedNull = await provider.ResolveAsync(
            "academy.athlete",
            nullBranchAthlete.Id,
            scope,
            CancellationToken.None
        );
        resolvedNull.Should().BeNull();

        var resolved = await provider.ResolveByNaturalKeysBatchAsync(
            "academy.athlete",
            ["ATH-101", "ATH-102", "ATH-103"],
            scope,
            CancellationToken.None
        );
        resolved.Keys.Should().BeEquivalentTo(["ATH-101"]);
    }

    [Fact]
    public async Task SearchAndResolve_TenantWideCaller_ShouldAllowNullBranchRecords()
    {
        var tenantId = Guid.NewGuid();
        var nullBranchAthlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PrimaryBranchId = null,
            MembershipNumber = "ATH-GLOBAL-1",
            FirstNameEn = "Nadia",
            LastNameEn = "Global",
            Status = "Active",
        };
        var emptyBranchOffering = new ProgramOffering
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            BranchId = Guid.Empty,
            NameEn = "Winter Clinic Global",
        };

        var scopeResolver = CreateBranchRestrictedResolver(
            tenantId,
            Guid.NewGuid(),
            hasTenantWide: true
        );
        var provider = CreateProvider(
            athletes: [nullBranchAthlete],
            offerings: [emptyBranchOffering],
            scopeResolver: scopeResolver
        );

        var scope = EntityLookupScope.ForTenants([tenantId]);
        var athleteSearch = await provider.SearchAsync(
            new EntityLookupRequest("academy.athlete", "Nadia", 1, 20),
            scope,
            CancellationToken.None
        );
        Assert.Single(athleteSearch.Items).Item.Id.Should().Be(nullBranchAthlete.Id);

        var offeringSearch = await provider.SearchAsync(
            new EntityLookupRequest("academy.offering", "Winter Clinic", 1, 20),
            scope,
            CancellationToken.None
        );
        Assert.Single(offeringSearch.Items).Item.Id.Should().Be(emptyBranchOffering.Id);

        var resolved = await provider.ResolveByNaturalKeysBatchAsync(
            "academy.athlete",
            ["ATH-GLOBAL-1"],
            scope,
            CancellationToken.None
        );
        resolved.Keys.Should().Contain("ATH-GLOBAL-1");
    }

    private static IOperationalScopeAccessResolver CreateBranchRestrictedResolver(
        Guid tenantId,
        Guid allowedBranchId,
        bool hasTenantWide
    )
    {
        var resolver = Substitute.For<IOperationalScopeAccessResolver>();
        resolver
            .HasTenantWideScopeAsync(
                tenantId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(hasTenantWide);
        resolver
            .GetAccessibleBranchIdsAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                hasTenantWide
                    ? ci.ArgAt<IReadOnlyCollection<Guid>>(1).ToList()
                    : ci.ArgAt<IReadOnlyCollection<Guid>>(1)
                        .Where(id => id == allowedBranchId)
                        .ToList()
            );
        return resolver;
    }

    private static AcademyEntityLookupProvider CreateProvider(
        List<ProgramOffering>? offerings = null,
        List<AcademyAthlete>? athletes = null,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        var fls = Substitute.For<IRestrictedFieldsResolver>();
        fls.GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        return new AcademyEntityLookupProvider(
            CreateRepoStub<AcademySeason>([]),
            CreateRepoStub<AcademyProgram>([]),
            CreateRepoStub(offerings ?? []),
            CreateRepoStub(athletes ?? []),
            CreateRepoStub<AcademyTrial>([]),
            CreateRepoStub<AcademyEnrollment>([]),
            CreateRepoStub<TrainingGroup>([]),
            CreateRepoStub<TrainingSession>([]),
            CreateRepoStub<ExternalLocation>([]),
            scopeResolver ?? Substitute.For<IOperationalScopeAccessResolver>(),
            fls
        );
    }

    private static IAcademyRepository<TEntity> CreateRepoStub<TEntity>(List<TEntity> items)
        where TEntity : Entity<Guid>
    {
        var repo = Substitute.For<IAcademyRepository<TEntity>>();
        repo.AsNoTracking().Returns(_ => items.AsQueryable());
        repo.AsNoTrackingIgnoreFilters().Returns(_ => items.AsQueryable());
        repo.FindAsync(Arg.Any<Expression<Func<TEntity, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                items.Where(ci.ArgAt<Expression<Func<TEntity, bool>>>(0).Compile()).ToList()
            );
        return repo;
    }
}
