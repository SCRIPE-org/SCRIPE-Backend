using AstraFlow.Assertions;
using AstraFlow.Mapper;
using AstraFlow.Testing;
using Core.Application.Abstractions;
using Core.Application.Security;
using Core.Infrastructure.Database;
using Hrms.Application.Queries;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using Hrms.Infrastructure.Persistence;
using Hrms.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Hrms.Application.Tests.Security;

/// <summary>
/// Regression tests verifying fail-closed operational branch boundaries across
/// <see cref="HrmsBranchScopeHelper"/>, SQL-pushed <see cref="HrmsStaffLookupProvider"/> queries,
/// <see cref="GetStaffMembersQueryHandler"/>, and <see cref="HrmsEntityExistenceChecker"/>
/// (including null-branch isolation, PAT restrictions, and encrypted/plaintext staff ownership checks).
/// </summary>
public sealed class HrmsOperationalScopeNegativeTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _otherTenantId = Guid.NewGuid();
    private readonly Guid _branchA = Guid.NewGuid();
    private readonly Guid _branchB = Guid.NewGuid();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IOperationalScopeAccessResolver _branchAResolver =
        Substitute.For<IOperationalScopeAccessResolver>();

    public HrmsOperationalScopeNegativeTests()
    {
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
        _idEncryption
            .TryDecrypt(Arg.Any<string>())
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
                HrmsBranchScopeHelper.BranchOverridePermission,
                Arg.Any<CancellationToken>()
            )
            .Returns(false);
        _branchAResolver
            .CanAccessBranchAsync(
                _tenantId,
                _branchA,
                HrmsBranchScopeHelper.BranchOverridePermission,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _branchAResolver
            .CanAccessBranchAsync(
                _tenantId,
                _branchB,
                HrmsBranchScopeHelper.BranchOverridePermission,
                Arg.Any<CancellationToken>()
            )
            .Returns(false);
        _branchAResolver
            .GetAccessibleBranchIdsAsync(
                _tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                HrmsBranchScopeHelper.BranchOverridePermission,
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
            {
                var req = ci.Arg<IReadOnlyCollection<Guid>>();
                return req.Contains(_branchA) ? new[] { _branchA } : Array.Empty<Guid>();
            });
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
        user.HasPermission(HrmsBranchScopeHelper.BranchOverridePermission)
            .Returns(rawOverridePermission);
        user.CanAccessTenant(Arg.Any<Guid>()).Returns(ci => ci.Arg<Guid>() == _tenantId);
        return user;
    }

    private static SqlServerHrmsDbContext CreateContext(ICurrentUser currentUser)
    {
        var options = new DbContextOptionsBuilder<SqlServerHrmsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new SqlServerHrmsDbContext(options, new DatabaseOptions(), currentUser);
    }

    private StaffMember MakeStaff(Guid tenantId, Guid? branchId, string firstName, string code) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            HomeBranchId = branchId,
            FirstName = firstName,
            LastName = "Worker",
            FullName = $"{firstName} Worker",
            EmployeeCode = code,
            Email = $"{firstName.ToLowerInvariant()}@scripe.test",
            IsActive = true,
            HireDate = DateTime.UtcNow,
        };

    [Fact]
    public async Task HrmsBranchScopeHelper_DoesNotFailOpen_ForUnassignedStaffOrRawPermissionBypass()
    {
        var callerWithRawPermOnly = BranchACaller(rawOverridePermission: true);
        var protectedPat = BranchACaller(isSystemProtected: true, isPat: true);

        Assert.False(HrmsBranchScopeHelper.IsTenantWideBypass(protectedPat));
        Assert.False(
            await HrmsBranchScopeHelper.HasTenantWideScopeAsync(
                _branchAResolver,
                callerWithRawPermOnly,
                CancellationToken.None
            )
        );

        // Tenant has ONLY HomeBranchId == null staff (nonEmpty.Count == 0): must short-circuit empty.
        var (emptyShortCircuit, emptyAllowed, _) =
            await HrmsBranchScopeHelper.ResolveListBranchFilterAsync(
                _branchAResolver,
                callerWithRawPermOnly,
                _ => Task.FromResult<IReadOnlyList<Guid>?>(Array.Empty<Guid>()),
                CancellationToken.None
            );
        Assert.True(emptyShortCircuit);
        Assert.Empty(emptyAllowed!);

        // Caller accesses ALL populated branches (BranchA) alongside unassigned null-branch HQ staff:
        // must STILL return AllowedBranchIds = [BranchA] (never null) so null-branch rows stay excluded.
        var (fullBranchesShortCircuit, fullBranchesAllowed, _) =
            await HrmsBranchScopeHelper.ResolveListBranchFilterAsync(
                _branchAResolver,
                callerWithRawPermOnly,
                _ => Task.FromResult<IReadOnlyList<Guid>?>(new[] { _branchA }),
                CancellationToken.None
            );
        Assert.False(fullBranchesShortCircuit);
        Assert.NotNull(fullBranchesAllowed);
        Assert.Equal(new[] { _branchA }, fullBranchesAllowed!);
    }

    [Fact]
    public async Task GetStaffMembers_ExcludesUnassignedNullBranchStaff_EvenWhenBranchAIsOnlyPopulatedBranch()
    {
        var caller = BranchACaller();
        await using var ctx = CreateContext(caller);
        var staffA = MakeStaff(_tenantId, _branchA, "Amira", "EMP-001");
        var staffUnassigned = MakeStaff(_tenantId, null, "Headquarters", "EMP-002");
        ctx.StaffMembers.AddRange(staffA, staffUnassigned);
        await ctx.SaveChangesAsync();

        var repo = new StaffMemberRepository(ctx);
        var handler = new GetStaffMembersQueryHandler(
            repo,
            _idEncryption,
            new SecureIdMapper(new TestSecureIdCodec()),
            currentUser: caller,
            scopeResolver: _branchAResolver
        );

        var res = await handler.Handle(new GetStaffMembersQuery(1, 20), CancellationToken.None);

        res.IsSuccess.Should().BeTrue();
        res.Value.TotalCount.Should().Be(1);
        res.Value.Items.Should().ContainSingle();
        res.Value.Items[0].FirstName.Should().Be("Amira");
    }

    [Fact]
    public async Task HrmsStaffLookupProvider_ExcludesBranchBAndUnassignedNullBranch_WithExactTotalCount()
    {
        var caller = BranchACaller();
        await using var ctx = CreateContext(caller);
        var staffA = MakeStaff(_tenantId, _branchA, "Ali", "EMP-101");
        var staffB = MakeStaff(_tenantId, _branchB, "Badr", "EMP-102");
        var staffNull = MakeStaff(_tenantId, null, "Unassigned", "EMP-103");
        var staffOtherTenant = MakeStaff(_otherTenantId, _branchA, "Foreign", "EMP-104");
        ctx.StaffMembers.AddRange(staffA, staffB, staffNull, staffOtherTenant);
        await ctx.SaveChangesAsync();

        var restrictedFields = Substitute.For<IRestrictedFieldsResolver>();
        restrictedFields
            .GetRestrictedFieldsAsync("staff-members", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase));

        var provider = new HrmsStaffLookupProvider(
            new StaffMemberRepository(ctx),
            restrictedFields,
            caller,
            _branchAResolver
        );
        var scope = EntityLookupScope.ForTenants([_tenantId]);

        var page = await provider.SearchAsync(
            new EntityLookupRequest(HrmsStaffLookupProvider.StaffMemberKey, null, 1, 20),
            scope,
            CancellationToken.None
        );
        var resolvedA = await provider.ResolveAsync(
            HrmsStaffLookupProvider.StaffMemberKey,
            staffA.Id,
            scope,
            CancellationToken.None
        );
        var resolvedB = await provider.ResolveAsync(
            HrmsStaffLookupProvider.StaffMemberKey,
            staffB.Id,
            scope,
            CancellationToken.None
        );
        var resolvedNull = await provider.ResolveAsync(
            HrmsStaffLookupProvider.StaffMemberKey,
            staffNull.Id,
            scope,
            CancellationToken.None
        );

        page.TotalCount.Should().Be(1);
        page.Items.Should().ContainSingle().Which.Item.Id.Should().Be(staffA.Id);
        resolvedA.Should().NotBeNull();
        resolvedB.Should().BeNull();
        resolvedNull.Should().BeNull();

        // Fail closed when currentUser or scopeResolver is missing
        var unconfiguredProvider = new HrmsStaffLookupProvider(
            new StaffMemberRepository(ctx),
            restrictedFields
        );
        var failClosedPage = await unconfiguredProvider.SearchAsync(
            new EntityLookupRequest(HrmsStaffLookupProvider.StaffMemberKey, null, 1, 20),
            scope,
            CancellationToken.None
        );
        failClosedPage.Items.Should().BeEmpty();
        failClosedPage.TotalCount.Should().Be(0);
    }

    [Fact]
    public async Task HrmsEntityExistenceChecker_EnforcesBranchIsolationAcrossAllHandledEntityKeys()
    {
        var staffA = MakeStaff(_tenantId, _branchA, "Allowed", "EMP-201");
        var staffB = MakeStaff(_tenantId, _branchB, "Forbidden", "EMP-202");
        var staffNull = MakeStaff(_tenantId, null, "Unassigned", "EMP-203");
        var foreignStaff = MakeStaff(_otherTenantId, _branchA, "Foreign", "EMP-204");

        var staffRepo = Substitute.For<IStaffMemberRepository>();
        var allStaff = new[] { staffA, staffB, staffNull, foreignStaff };
        foreach (var s in allStaff)
        {
            staffRepo.GetByIdAsync(s.Id, Arg.Any<CancellationToken>()).Returns(s);
        }
        staffRepo
            .FindAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<StaffMember, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
            {
                var pred = ci.Arg<System.Linq.Expressions.Expression<Func<StaffMember, bool>>>()
                    .Compile();
                return allStaff.Where(pred).ToList();
            });
        staffRepo
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                var ids = ci.Arg<IEnumerable<Guid>>().ToHashSet();
                return allStaff.Where(s => ids.Contains(s.Id)).ToList();
            });

        var certA = new Certification
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StaffMemberId = _idEncryption.Encrypt(staffA.Id),
        };
        var certB = new Certification
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StaffMemberId = staffB.Id.ToString(),
        };
        var certNull = new Certification
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StaffMemberId = staffNull.Id.ToString(),
        };
        var certRepo = Substitute.For<ICertificationRepository>();
        certRepo.GetByIdAsync(certA.Id, Arg.Any<CancellationToken>()).Returns(certA);
        certRepo.GetByIdAsync(certB.Id, Arg.Any<CancellationToken>()).Returns(certB);
        certRepo.GetByIdAsync(certNull.Id, Arg.Any<CancellationToken>()).Returns(certNull);
        certRepo
            .FindAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<Certification, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new[] { certA, certB, certNull });

        var candA = new Candidate
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            IntendedBranchId = _branchA,
        };
        var candB = new Candidate
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            IntendedBranchId = _branchB,
        };
        var candNull = new Candidate
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            IntendedBranchId = null,
        };
        var candRepo = Substitute.For<ICandidateRepository>();
        candRepo.GetByIdAsync(candA.Id, Arg.Any<CancellationToken>()).Returns(candA);
        candRepo.GetByIdAsync(candB.Id, Arg.Any<CancellationToken>()).Returns(candB);
        candRepo.GetByIdAsync(candNull.Id, Arg.Any<CancellationToken>()).Returns(candNull);
        candRepo
            .FindAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<Candidate, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new[] { candA, candB, candNull });

        var checker = new HrmsEntityExistenceChecker(
            staffRepo,
            Substitute.For<IEmploymentRecordRepository>(),
            Substitute.For<IStaffAssignmentRepository>(),
            Substitute.For<IStaffCompetencyRepository>(),
            Substitute.For<IQualificationRepository>(),
            certRepo,
            Substitute.For<IStaffAvailabilityRepository>(),
            candRepo,
            BranchACaller(),
            _branchAResolver,
            _idEncryption
        );

        Assert.True(await checker.ExistsAsync("hrms.staff-member", staffA.Id, _tenantId));
        Assert.False(await checker.ExistsAsync("hrms.staff-member", staffB.Id, _tenantId));
        Assert.False(await checker.ExistsAsync("hrms.staff-member", staffNull.Id, _tenantId));
        Assert.False(await checker.ExistsAsync("hrms.staff-member", foreignStaff.Id, null));

        Assert.True(await checker.ExistsAsync("hrms.certification", certA.Id, _tenantId));
        Assert.False(await checker.ExistsAsync("hrms.certification", certB.Id, _tenantId));
        Assert.False(await checker.ExistsAsync("hrms.certification", certNull.Id, _tenantId));

        Assert.True(await checker.ExistsAsync("hrms.candidate", candA.Id, _tenantId));
        Assert.False(await checker.ExistsAsync("hrms.candidate", candB.Id, _tenantId));
        Assert.False(await checker.ExistsAsync("hrms.candidate", candNull.Id, _tenantId));

        var batchCerts = await checker.ExistsBatchAsync(
            "hrms.certification",
            [certA.Id, certB.Id, certNull.Id],
            _tenantId
        );
        batchCerts.Should().BeEquivalentTo([certA.Id]);

        var batchStaff = await checker.ExistsBatchAsync(
            "hrms.staff-member",
            [staffA.Id, staffB.Id, staffNull.Id, foreignStaff.Id],
            _tenantId
        );
        batchStaff.Should().BeEquivalentTo([staffA.Id]);

        var batchCands = await checker.ExistsBatchAsync(
            "hrms.candidate",
            [candA.Id, candB.Id, candNull.Id],
            _tenantId
        );
        batchCands.Should().BeEquivalentTo([candA.Id]);
    }

    [Fact]
    public async Task HrmsBranchScopeHelper_PrefersEffectiveTenantId_OverHomeTenantOverride()
    {
        var resolver = Substitute.For<IOperationalScopeAccessResolver>();
        resolver
            .HasTenantWideScopeAsync(
                _tenantId,
                HrmsBranchScopeHelper.BranchOverridePermission,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        resolver
            .HasTenantWideScopeAsync(
                _otherTenantId,
                HrmsBranchScopeHelper.BranchOverridePermission,
                Arg.Any<CancellationToken>()
            )
            .Returns(false);
        resolver
            .GetAccessibleBranchIdsAsync(
                _otherTenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                HrmsBranchScopeHelper.BranchOverridePermission,
                Arg.Any<CancellationToken>()
            )
            .Returns(Array.Empty<Guid>());

        var switchedCaller = Substitute.For<ICurrentUser>();
        switchedCaller.TenantId.Returns(_tenantId);
        switchedCaller.EffectiveTenantId.Returns(_otherTenantId);
        switchedCaller.IsAuthenticated.Returns(true);
        switchedCaller.IsSystemProtectedAdmin.Returns(false);
        switchedCaller.IsPersonalAccessToken.Returns(false);
        switchedCaller
            .CanAccessTenant(Arg.Any<Guid>())
            .Returns(ci => ci.Arg<Guid>() == _tenantId || ci.Arg<Guid>() == _otherTenantId);

        Assert.False(
            await HrmsBranchScopeHelper.HasTenantWideScopeAsync(
                resolver,
                switchedCaller,
                CancellationToken.None
            )
        );
        Assert.False(
            await HrmsBranchScopeHelper.CanAccessStaffBranchAsync(
                resolver,
                switchedCaller,
                null,
                CancellationToken.None
            )
        );

        var listFilter = await HrmsBranchScopeHelper.ResolveListBranchFilterAsync(
            resolver,
            switchedCaller,
            _ => Task.FromResult<IReadOnlyList<Guid>?>(new[] { _branchA }),
            CancellationToken.None
        );
        Assert.True(listFilter.ShortCircuitEmpty);
        Assert.NotNull(listFilter.AllowedBranchIds);
        Assert.Empty(listFilter.AllowedBranchIds);
        Assert.False(listFilter.PostFilterFallback);

        await resolver
            .Received()
            .HasTenantWideScopeAsync(
                _otherTenantId,
                HrmsBranchScopeHelper.BranchOverridePermission,
                Arg.Any<CancellationToken>()
            );
        await resolver
            .DidNotReceive()
            .HasTenantWideScopeAsync(
                _tenantId,
                HrmsBranchScopeHelper.BranchOverridePermission,
                Arg.Any<CancellationToken>()
            );
    }
}
