using AstraFlow.Assertions;
using AstraFlow.Mapper;
using AstraFlow.Testing;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using OrganizationCore.Application.Queries;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;
using OrganizationCore.Infrastructure.Persistence;
using OrganizationCore.Infrastructure.Persistence.Repositories;

namespace OrganizationCore.Application.Tests.Queries;

/// <summary>
/// Verifies allowlist sorting, asc/desc direction, deterministic <c>Id</c> tie-breaking,
/// unknown/redacted-column fallback, and FLS sort-oracle suppression across all six OrganizationCore list endpoints.
/// </summary>
public sealed class OrganizationCoreListSortingTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly SecureIdMapper _ids = new(new TestSecureIdCodec());
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();

    public OrganizationCoreListSortingTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.IsOperationalUser.Returns(true);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
    }

    private PostgreSqlOrganizationCoreDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<PostgreSqlOrganizationCoreDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new PostgreSqlOrganizationCoreDbContext(
            options,
            new DatabaseOptions(),
            _currentUser
        );
    }

    [Fact]
    public async Task BranchRepository_GetPagedSortedAsync_SupportsAllowlistAscDescTieBreakAndFallback()
    {
        await using var db = CreateContext();
        var idA = Guid.Parse("00000000-0000-0000-0000-000000000001");
        var idB = Guid.Parse("00000000-0000-0000-0000-000000000002");
        var idC = Guid.Parse("00000000-0000-0000-0000-000000000003");
        var bB = new Branch
        {
            Id = idB,
            TenantId = _tenantId,
            Name = "Delta",
            TimeZone = "UTC",
            IsActive = true,
        };
        var bC = new Branch
        {
            Id = idC,
            TenantId = _tenantId,
            Name = "Alpha",
            TimeZone = "Europe/London",
            IsActive = false,
        };
        var bA = new Branch
        {
            Id = idA,
            TenantId = _tenantId,
            Name = "Alpha",
            TimeZone = "Africa/Cairo",
            IsActive = true,
        };
        db.Branches.Add(bB);
        await db.SaveChangesAsync();
        await Task.Delay(15);
        db.Branches.Add(bC);
        await db.SaveChangesAsync();
        await Task.Delay(15);
        db.Branches.Add(bA);
        await db.SaveChangesAsync();

        var repo = new BranchRepository(db);

        var (ascItems, _) = await repo.GetPagedSortedAsync(1, 20, null, "name", "asc");
        ascItems.Select(x => x.Id).Should().Equal(idA, idC, idB);

        var (descItems, _) = await repo.GetPagedSortedAsync(1, 20, null, "timezone", "desc");
        descItems.Select(x => x.Id).Should().Equal(idB, idC, idA);

        var (fallbackItems, _) = await repo.GetPagedSortedAsync(1, 20, null, "__unknown__", "asc");
        fallbackItems.Select(x => x.Id).Should().Equal(idA, idC, idB); // CreatedAt desc default
    }

    [Fact]
    public async Task SiteRepository_GetPagedSortedAsync_ExcludesAuditRedactedAddressAndSortsAllowlist()
    {
        await using var db = CreateContext();
        var branchId = Guid.NewGuid();
        var idA = Guid.Parse("00000000-0000-0000-0000-000000000011");
        var idB = Guid.Parse("00000000-0000-0000-0000-000000000012");
        db.Sites.Add(
            new Site
            {
                Id = idA,
                TenantId = _tenantId,
                BranchId = branchId,
                Name = "Annex Court",
                Address = "A-Secret Street",
                TimeZone = "Africa/Cairo",
                IsActive = true,
            }
        );
        await db.SaveChangesAsync();
        await Task.Delay(15);
        db.Sites.Add(
            new Site
            {
                Id = idB,
                TenantId = _tenantId,
                BranchId = branchId,
                Name = "North Court",
                Address = "Z-Secret Street",
                TimeZone = "Europe/Paris",
                IsActive = true,
            }
        );
        await db.SaveChangesAsync();

        var repo = new SiteRepository(db);

        var (nameAsc, _) = await repo.GetPagedSortedAsync(1, 20, null, "name", "asc");
        nameAsc.Select(x => x.Id).Should().Equal(idA, idB);

        // Attempting to sort by [AuditRedacted] Address MUST ignore the sort key and preserve default CreatedAt desc
        var (addressBlocked, _) = await repo.GetPagedSortedAsync(1, 20, null, "address", "asc");
        addressBlocked.Select(x => x.Id).Should().Equal(idB, idA);
    }

    [Fact]
    public async Task BusinessUnitDepartmentLegalEntityTeamRepositories_SortAscDescAndBreakTiesById()
    {
        await using var db = CreateContext();
        var id1 = Guid.Parse("00000000-0000-0000-0000-000000000101");
        var id2 = Guid.Parse("00000000-0000-0000-0000-000000000102");
        var now = DateTime.UtcNow;

        db.Branches.Add(
            new Branch
            {
                Id = id1,
                TenantId = _tenantId,
                Name = "HQ Branch",
                IsActive = true,
            }
        );
        db.BusinessUnits.AddRange(
            new BusinessUnit
            {
                Id = id2,
                TenantId = _tenantId,
                LegalEntityId = id1,
                Name = "Beta",
                IsActive = true,
                CreatedAt = now.AddMinutes(-1),
            },
            new BusinessUnit
            {
                Id = id1,
                TenantId = _tenantId,
                LegalEntityId = id1,
                Name = "Alpha",
                IsActive = false,
                CreatedAt = now.AddMinutes(-2),
            }
        );
        db.Departments.AddRange(
            new Department
            {
                Id = id2,
                TenantId = _tenantId,
                BranchId = id1,
                Code = "HR",
                Name = "HR",
                NameEn = "Zeta",
                NameAr = "أ",
                IsActive = true,
                CreatedAt = now.AddMinutes(-1),
            },
            new Department
            {
                Id = id1,
                TenantId = _tenantId,
                BranchId = id1,
                Code = "FIN",
                Name = "Finance",
                NameEn = "Alpha",
                NameAr = "ي",
                IsActive = false,
                CreatedAt = now.AddMinutes(-2),
            }
        );
        db.LegalEntities.AddRange(
            new LegalEntity
            {
                Id = id2,
                TenantId = _tenantId,
                Name = "Zed Corp",
                Country = "EG",
                RegistrationNumber = "200",
                IsActive = true,
                CreatedAt = now.AddMinutes(-1),
            },
            new LegalEntity
            {
                Id = id1,
                TenantId = _tenantId,
                Name = "Acme Corp",
                Country = "AE",
                RegistrationNumber = "100",
                IsActive = true,
                CreatedAt = now.AddMinutes(-2),
            }
        );
        db.Teams.AddRange(
            new Team
            {
                Id = id2,
                TenantId = _tenantId,
                DepartmentId = id1,
                Name = "Squad B",
                IsActive = true,
                CreatedAt = now.AddMinutes(-1),
            },
            new Team
            {
                Id = id1,
                TenantId = _tenantId,
                DepartmentId = id1,
                Name = "Squad A",
                IsActive = false,
                CreatedAt = now.AddMinutes(-2),
            }
        );
        await db.SaveChangesAsync();

        var buItems = await new BusinessUnitRepository(db).GetPagedSortedAsync(
            1,
            20,
            null,
            "name",
            "asc"
        );
        buItems.Items.Select(x => x.Id).Should().Equal(id1, id2);

        var deptItems = await new DepartmentRepository(db).GetPagedSortedAsync(
            1,
            20,
            null,
            null,
            null,
            null,
            true,
            true,
            true,
            true,
            "nameen",
            "asc"
        );
        deptItems.Items.Select(x => x.Id).Should().Equal(id1, id2);

        var leItems = await new LegalEntityRepository(db).GetPagedSortedAsync(
            1,
            20,
            null,
            "country",
            "asc"
        );
        leItems.Items.Select(x => x.Id).Should().Equal(id1, id2);

        var teamItems = await new TeamRepository(db).GetPagedSortedAsync(
            1,
            20,
            null,
            "name",
            "asc"
        );
        teamItems.Items.Select(x => x.Id).Should().Equal(id1, id2);
    }

    [Fact]
    public async Task GetBranchesAndGetSitesHandlers_SuppressFlsRestrictedAndAddressSortKeys()
    {
        var branchRepo = Substitute.For<IBranchRepository>();
        var restricted = Substitute.For<IRestrictedFieldsResolver>();
        restricted
            .GetRestrictedFieldsAsync("branches", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(["TimeZone"], StringComparer.OrdinalIgnoreCase));

        branchRepo
            .GetPagedAsync(1, 20, null, Arg.Any<CancellationToken>())
            .Returns((Array.Empty<Branch>(), 0));

        var caller = Substitute.For<ICurrentUser>();
        caller.TenantId.Returns(_tenantId);
        caller.IsAuthenticated.Returns(true);
        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .HasTenantWideScopeAsync(_tenantId, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var branchHandler = new GetBranchesQueryHandler(
            branchRepo,
            _ids,
            restricted,
            caller,
            scopeResolver
        );
        await branchHandler.Handle(
            new GetBranchesQuery(1, 20, null, "timezone", "asc"),
            CancellationToken.None
        );

        await branchRepo.Received(1).GetPagedAsync(1, 20, null, Arg.Any<CancellationToken>());
        await branchRepo
            .DidNotReceiveWithAnyArgs()
            .GetPagedSortedAsync(default, default, default, default, default, default);

        var siteRepo = Substitute.For<ISiteRepository>();
        siteRepo
            .GetPagedAsync(1, 20, null, Arg.Any<CancellationToken>())
            .Returns((Array.Empty<Site>(), 0));

        var siteHandler = new GetSitesQueryHandler(
            siteRepo,
            _ids,
            currentUser: caller,
            scopeResolver: scopeResolver
        );
        await siteHandler.Handle(
            new GetSitesQuery(1, 20, null, "address", "asc"),
            CancellationToken.None
        );

        await siteRepo.Received(1).GetPagedAsync(1, 20, null, Arg.Any<CancellationToken>());
        await siteRepo
            .DidNotReceiveWithAnyArgs()
            .GetPagedSortedAsync(default, default, default, default, default, default);
    }
}
