using AstraFlow.Assertions;
using AstraFlow.Mapper;
using AstraFlow.Testing;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Application.Localization;
using Core.Application.Security;
using Core.Infrastructure.Database;
using Core.Infrastructure.DataExchange;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands;
using Hrms.Application.DTOs;
using Hrms.Application.Queries;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using Hrms.Infrastructure.DataExchange;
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
        user.IsSystemProtectedUser.Returns(isSystemProtected);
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
        switchedCaller.IsSystemProtectedUser.Returns(false);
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

    private StaffMember MakeLinkedStaff(Guid branchId, Guid identityUserId, string code)
    {
        var s = MakeStaff(_tenantId, branchId, "Linked", code);
        s.IdentityUserId = identityUserId;
        return s;
    }

    [Fact]
    public async Task OperationalScopeCacheStamps_BumpOnAuthorizedMutations_AndNeverBumpWhenBranchRefused()
    {
        var uow = Substitute.For<IHrmsUnitOfWork>();
        var localizer = Substitute.For<ILocalizer>();
        var staffRepo = Substitute.For<IStaffMemberRepository>();
        var lifecycleRepo = Substitute.For<IEmploymentLifecycleChangeRepository>();
        var branchReader = Substitute.For<IBranchReader>();
        var deptReader = Substitute.For<IDepartmentReader>();
        var userReader = Substitute.For<IUserReader>();
        var customerAccountReader = Substitute.For<ICustomerAccountReader>();
        var jobDefRepo = Substitute.For<IJobDefinitionRepository>();
        var jobGradeRepo = Substitute.For<IJobGradeRepository>();
        var assignRepo = Substitute.For<IStaffAssignmentRepository>();
        var staffReader = Substitute.For<IStaffReader>();
        var entityTypes = Substitute.For<IEntityTypeRegistry>();
        var entityExistence = Substitute.For<IEntityExistenceRegistry>();
        var cacheStamp = Substitute.For<IOperationalScopeCacheStampService>();

        var prevIdentityId = Guid.NewGuid();
        var nextIdentityId = Guid.NewGuid();
        var branchA2 = Guid.NewGuid();
        var siteId = Guid.NewGuid();

        var caller = BranchACaller();
        var multiBranchResolver = Substitute.For<IOperationalScopeAccessResolver>();
        multiBranchResolver
            .CanAccessBranchAsync(
                _tenantId,
                Arg.Any<Guid>(),
                HrmsBranchScopeHelper.BranchOverridePermission,
                Arg.Any<CancellationToken>()
            )
            .Returns(ci => ci.ArgAt<Guid>(1) == _branchA || ci.ArgAt<Guid>(1) == branchA2);

        branchReader
            .GetByIdAsync(_tenantId, _branchA, Arg.Any<CancellationToken>())
            .Returns(new BranchSummary(_branchA, _tenantId, "Branch A", "BA", true));
        branchReader
            .GetByIdAsync(_tenantId, branchA2, Arg.Any<CancellationToken>())
            .Returns(new BranchSummary(branchA2, _tenantId, "Branch A2", "BA2", true));
        branchReader
            .GetByIdAsync(_tenantId, _branchB, Arg.Any<CancellationToken>())
            .Returns(new BranchSummary(_branchB, _tenantId, "Branch B", "BB", true));
        customerAccountReader
            .GetByIdAsync(_tenantId, nextIdentityId, Arg.Any<CancellationToken>())
            .Returns(
                new CustomerAccountSummary(
                    nextIdentityId,
                    _tenantId,
                    "linked.user",
                    "linked@scripe.test"
                )
            );
        userReader
            .GetByIdAsync(_tenantId, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Error.NotFound(ErrorCodes.NotFound, "not-user"));

        // 1. UpdateStaffMember: refused on Branch B -> 0 stamp bumps; authorized placement + IdentityUserId change -> bumps both
        var staffB = MakeLinkedStaff(_branchB, prevIdentityId, "EMP-B1");
        staffRepo.GetByIdAsync(staffB.Id, Arg.Any<CancellationToken>()).Returns(staffB);
        var locks = Substitute.For<IDistributedLock>();
        locks
            .TryAcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(_ => (IAsyncDisposable?)Substitute.For<IAsyncDisposable>());
        var updateHandler = new UpdateStaffMemberCommandHandler(
            staffRepo,
            _idEncryption,
            uow,
            userReader,
            customerAccountReader,
            branchReader,
            deptReader,
            jobDefRepo,
            jobGradeRepo,
            localizer,
            caller,
            lifecycleRepo,
            multiBranchResolver,
            cacheStamp,
            locks
        );
        var refusedUpdate = await updateHandler.Handle(
            new UpdateStaffMemberCommand(
                _idEncryption.Encrypt(staffB.Id),
                null,
                "Refused",
                "Worker",
                "refused@scripe.test"
            ),
            CancellationToken.None
        );
        refusedUpdate.IsFailure.Should().BeTrue();
        refusedUpdate.Error.Type.Should().Be(ErrorType.Forbidden);
        await cacheStamp.DidNotReceiveWithAnyArgs().BumpAsync(default, default, default);

        var staffA = MakeLinkedStaff(_branchA, prevIdentityId, "EMP-A1");
        staffRepo.GetByIdAsync(staffA.Id, Arg.Any<CancellationToken>()).Returns(staffA);
        var okUpdate = await updateHandler.Handle(
            new UpdateStaffMemberCommand(
                _idEncryption.Encrypt(staffA.Id),
                _idEncryption.Encrypt(nextIdentityId),
                "Updated",
                "Worker",
                "updated@scripe.test",
                HomeBranchId: _idEncryption.Encrypt(branchA2)
            ),
            CancellationToken.None
        );
        okUpdate.IsSuccess.Should().BeTrue();
        var acquiredLinks = locks
            .ReceivedCalls()
            .Select(call => (string)call.GetArguments()[0]!)
            .ToArray();
        Assert.Equal(
            new[] { prevIdentityId, nextIdentityId }
                .Order()
                .Select(id => $"hrms:staff-link:{_tenantId:N}:{id:N}"),
            acquiredLinks
        );
        await cacheStamp
            .Received(1)
            .BumpAsync(nextIdentityId, _tenantId, Arg.Any<CancellationToken>());
        await cacheStamp
            .Received(1)
            .BumpAsync(prevIdentityId, _tenantId, Arg.Any<CancellationToken>());

        // 2. TransferEmployee: refused into Branch B -> 0 bumps; authorized back to Branch A -> bumps once
        cacheStamp.ClearReceivedCalls();
        var transferHandler = new TransferEmployeeCommandHandler(
            staffRepo,
            lifecycleRepo,
            branchReader,
            deptReader,
            _idEncryption,
            uow,
            localizer,
            caller,
            multiBranchResolver,
            cacheStamp
        );
        var refusedTransfer = await transferHandler.Handle(
            new TransferEmployeeCommand(
                _idEncryption.Encrypt(staffA.Id),
                _idEncryption.Encrypt(_branchB),
                null,
                null,
                DateTime.UtcNow
            ),
            CancellationToken.None
        );
        refusedTransfer.IsFailure.Should().BeTrue();
        refusedTransfer.Error.Type.Should().Be(ErrorType.Forbidden);
        await cacheStamp.DidNotReceiveWithAnyArgs().BumpAsync(default, default, default);

        var okTransfer = await transferHandler.Handle(
            new TransferEmployeeCommand(
                _idEncryption.Encrypt(staffA.Id),
                _idEncryption.Encrypt(_branchA),
                null,
                null,
                DateTime.UtcNow
            ),
            CancellationToken.None
        );
        okTransfer.IsSuccess.Should().BeTrue();
        await cacheStamp
            .Received(1)
            .BumpAsync(nextIdentityId, _tenantId, Arg.Any<CancellationToken>());

        // 3. Create / Update / Delete StaffAssignment -> bumps source & target stamps, refuses unassigned/Branch B
        cacheStamp.ClearReceivedCalls();
        staffA.HomeBranchId = _branchA;
        var staffAOther = MakeLinkedStaff(branchA2, prevIdentityId, "EMP-A2");
        staffRepo.GetByIdAsync(staffAOther.Id, Arg.Any<CancellationToken>()).Returns(staffAOther);
        staffReader
            .GetByIdAsync(_tenantId, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                Result<StaffSummary>.Success(
                    new StaffSummary(ci.ArgAt<Guid>(1), _tenantId, "Staff", "s@scripe.test", true)
                )
            );
        entityTypes
            .GetAll()
            .Returns([
                new EntityTypeItem(
                    "organization.site",
                    "OrganizationCore",
                    "Site",
                    "موقع",
                    "sites"
                ),
            ]);
        entityExistence
            .ExistsAsync("organization.site", siteId, _tenantId, Arg.Any<CancellationToken>())
            .Returns(true);

        var createAssign = new CreateStaffAssignmentCommandHandler(
            assignRepo,
            _idEncryption,
            uow,
            staffReader,
            entityTypes,
            entityExistence,
            localizer,
            caller,
            staffRepo,
            multiBranchResolver,
            cacheStamp
        );
        var encStaffA = _idEncryption.Encrypt(staffA.Id);
        var encStaffAOther = _idEncryption.Encrypt(staffAOther.Id);
        var encSite = _idEncryption.Encrypt(siteId);
        var createdAssign = await createAssign.Handle(
            new CreateStaffAssignmentCommand(encStaffA, encSite, "Primary", DateTime.UtcNow, null),
            CancellationToken.None
        );
        createdAssign.IsSuccess.Should().BeTrue();
        await cacheStamp
            .Received(1)
            .BumpAsync(nextIdentityId, _tenantId, Arg.Any<CancellationToken>());

        cacheStamp.ClearReceivedCalls();
        var assignEntity = new StaffAssignment
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StaffMemberId = encStaffA,
            OrganizationUnitId = encSite,
            AssignmentType = "Primary",
            ValidFrom = DateTime.UtcNow,
        };
        assignRepo
            .GetByIdAsync(assignEntity.Id, Arg.Any<CancellationToken>())
            .Returns(assignEntity);
        var updateAssign = new UpdateStaffAssignmentCommandHandler(
            assignRepo,
            _idEncryption,
            uow,
            staffReader,
            entityTypes,
            entityExistence,
            localizer,
            caller,
            staffRepo,
            multiBranchResolver,
            cacheStamp
        );
        var updatedAssign = await updateAssign.Handle(
            new UpdateStaffAssignmentCommand(
                _idEncryption.Encrypt(assignEntity.Id),
                encStaffAOther,
                encSite,
                "Secondary",
                DateTime.UtcNow,
                null
            ),
            CancellationToken.None
        );
        updatedAssign.IsSuccess.Should().BeTrue();
        await cacheStamp
            .Received(1)
            .BumpAsync(nextIdentityId, _tenantId, Arg.Any<CancellationToken>());
        await cacheStamp
            .Received(1)
            .BumpAsync(prevIdentityId, _tenantId, Arg.Any<CancellationToken>());

        cacheStamp.ClearReceivedCalls();
        var deleteAssign = new DeleteStaffAssignmentCommandHandler(
            assignRepo,
            _idEncryption,
            uow,
            localizer,
            caller,
            staffRepo,
            multiBranchResolver,
            cacheStamp
        );
        var deletedAssign = await deleteAssign.Handle(
            new DeleteStaffAssignmentCommand(_idEncryption.Encrypt(assignEntity.Id)),
            CancellationToken.None
        );
        deletedAssign.IsSuccess.Should().BeTrue();
        await cacheStamp
            .Received(1)
            .BumpAsync(prevIdentityId, _tenantId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task BulkScheduleAndShiftAssignment_RefuseAtomicallyWhenBatchSpansBranchBOrUnassignedStaff()
    {
        var caller = BranchACaller();
        var uow = Substitute.For<IHrmsUnitOfWork>();
        var staffRepo = Substitute.For<IStaffMemberRepository>();
        var staffA = MakeStaff(_tenantId, _branchA, "Allowed", "EMP-BA");
        var staffB = MakeStaff(_tenantId, _branchB, "Forbidden", "EMP-BB");
        var staffNull = MakeStaff(_tenantId, null, "Unassigned", "EMP-BN");
        staffRepo.GetByIdAsync(staffA.Id, Arg.Any<CancellationToken>()).Returns(staffA);
        staffRepo.GetByIdAsync(staffB.Id, Arg.Any<CancellationToken>()).Returns(staffB);
        staffRepo.GetByIdAsync(staffNull.Id, Arg.Any<CancellationToken>()).Returns(staffNull);

        var schedId = Guid.NewGuid();
        var schedRepo = Substitute.For<IWorkScheduleRepository>();
        schedRepo
            .GetByIdAsync(schedId, Arg.Any<CancellationToken>())
            .Returns(
                new WorkSchedule
                {
                    Id = schedId,
                    TenantId = _tenantId,
                    Name = "Main",
                }
            );
        var schedAssignRepo = Substitute.For<IStaffScheduleAssignmentRepository>();
        var bulkSchedHandler = new BulkAssignScheduleCommandHandler(
            schedAssignRepo,
            staffRepo,
            schedRepo,
            uow,
            caller,
            _idEncryption,
            _branchAResolver
        );
        var mixedSchedRes = await bulkSchedHandler.Handle(
            new BulkAssignScheduleCommand(
                new BulkAssignScheduleRequest(
                    [_idEncryption.Encrypt(staffA.Id), _idEncryption.Encrypt(staffB.Id)],
                    _idEncryption.Encrypt(schedId),
                    new DateOnly(2026, 5, 1),
                    null
                )
            ),
            CancellationToken.None
        );
        mixedSchedRes.IsFailure.Should().BeTrue();
        mixedSchedRes.Error.Type.Should().Be(ErrorType.Forbidden);
        await schedAssignRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());

        var shiftId = Guid.NewGuid();
        var shiftRepo = Substitute.For<IShiftTemplateRepository>();
        shiftRepo
            .GetByIdAsync(shiftId, Arg.Any<CancellationToken>())
            .Returns(
                new ShiftTemplate
                {
                    Id = shiftId,
                    TenantId = _tenantId,
                    Name = "AM",
                }
            );
        var shiftAssignRepo = Substitute.For<IStaffShiftAssignmentRepository>();
        var bulkShiftHandler = new BulkAssignShiftCommandHandler(
            shiftAssignRepo,
            staffRepo,
            shiftRepo,
            uow,
            caller,
            _idEncryption,
            _branchAResolver
        );
        var mixedShiftRes = await bulkShiftHandler.Handle(
            new BulkAssignShiftCommand(
                new BulkAssignShiftRequest(
                    [_idEncryption.Encrypt(staffA.Id), _idEncryption.Encrypt(staffNull.Id)],
                    _idEncryption.Encrypt(shiftId),
                    new DateOnly(2026, 5, 1),
                    new DateOnly(2026, 5, 2)
                )
            ),
            CancellationToken.None
        );
        mixedShiftRes.IsFailure.Should().BeTrue();
        mixedShiftRes.Error.Type.Should().Be(ErrorType.Forbidden);
        await shiftAssignRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AttendanceCsvPreview_AndImport_MaskAndSkipForeignAndNullBranchRows()
    {
        var caller = BranchACaller();
        await using var ctx = CreateContext(caller);
        var staffA = MakeStaff(_tenantId, _branchA, "Amr", "EMP-CSV-A");
        var staffB = MakeStaff(_tenantId, _branchB, "Bilal", "EMP-CSV-B");
        var staffNull = MakeStaff(_tenantId, null, "Noha", "EMP-CSV-N");
        ctx.StaffMembers.AddRange(staffA, staffB, staffNull);
        await ctx.SaveChangesAsync();

        var csv =
            "EmployeeCode,Date,CheckIn,CheckOut,Notes\n"
            + "EMP-CSV-A,2026-06-01,08:00,16:00,OK\n"
            + "EMP-CSV-B,2026-06-01,08:00,16:00,BranchB\n"
            + "EMP-CSV-N,2026-06-01,08:00,16:00,NullBranch";

        var streamEngine = new SpreadsheetStreamEngine();
        var previewService = new HrmsAttendanceBatchPreviewService(
            ctx,
            streamEngine,
            caller,
            _idEncryption,
            _branchAResolver
        );
        var preview = await previewService.PreviewCsvAsync(csv, "UTC", CancellationToken.None);
        preview.IsSuccess.Should().BeTrue();
        preview.Value.ValidRows.Should().Be(1);
        preview.Value.InvalidRows.Should().Be(2);
        preview.Value.Rows[0].IsValid.Should().BeTrue();
        preview.Value.Rows[1].IsValid.Should().BeFalse();
        preview.Value.Rows[1].StaffMemberId.Should().BeNull();
        preview.Value.Rows[1].StaffMemberName.Should().BeNull();
        preview.Value.Rows[2].IsValid.Should().BeFalse();
        preview.Value.Rows[2].StaffMemberId.Should().BeNull();
        preview.Value.Rows[2].StaffMemberName.Should().BeNull();

        var provider = new HrmsAttendanceDataExchangeProvider(
            ctx,
            caller,
            _branchAResolver,
            _idEncryption
        );
        var payloads = new List<DataExchangeRowPayload>();
        await using (var ms = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(csv)))
        {
            await foreach (var row in streamEngine.ReadRowsAsync(ms, "scope.csv", null))
            {
                payloads.Add(
                    new DataExchangeRowPayload(
                        row.SheetName,
                        row.RowNumber,
                        null,
                        new Dictionary<string, string?>(
                            row.Cells,
                            StringComparer.OrdinalIgnoreCase
                        ),
                        new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
                    )
                );
            }
        }

        var execCtx = new DataExchangeExecutionContext(
            _tenantId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            DataExchangeImportMode.Insert,
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "EmployeeCode",
                "Date",
                "CheckInTime",
                "CheckOutTime",
                "Notes",
            },
            DataExchangeIdentityOnboardingMode.StagedPendingInvite,
            false,
            "UTC",
            CancellationToken.None
        );

        var chunkRes = await provider.ExecuteChunkAsync(payloads, execCtx);
        chunkRes.ConfirmedNewCount.Should().Be(1);
        chunkRes.Outcomes.Count(o => o.Success).Should().Be(1);
        chunkRes.Outcomes.Count(o => !o.Success).Should().Be(2);
        chunkRes.Outcomes[0].Success.Should().BeTrue();
        chunkRes.Outcomes[1].ErrorCode.Should().Be("BRANCH_SCOPE_DENIED");
        chunkRes.Outcomes[2].ErrorCode.Should().Be("BRANCH_SCOPE_DENIED");

        var saved = await ctx.AttendanceRecords.IgnoreQueryFilters().ToListAsync();
        saved.Should().ContainSingle(r => r.StaffMemberId == staffA.Id);
    }

    [Fact]
    public async Task LeaveSelfService_AllowsInteractiveOwner_RefusesPatAndCrossBranchManager()
    {
        var ids = new SecureIdMapper(new TestSecureIdCodec());
        var employeeIdentityId = Guid.NewGuid();
        var staffB = MakeLinkedStaff(_branchB, employeeIdentityId, "EMP-SELF-B");
        var leaveTypeId = Guid.NewGuid();
        var leaveType = new LeaveType
        {
            Id = leaveTypeId,
            TenantId = _tenantId,
            NameEn = "Annual",
            NameAr = "سنوية",
            Code = "ANN",
            Category = LeaveCategory.Annual,
            IsActive = true,
        };

        var reqRepo = Substitute.For<ILeaveRequestRepository>();
        var staffRepo = Substitute.For<IStaffMemberRepository>();
        var ltRepo = Substitute.For<ILeaveTypeRepository>();
        var balRepo = Substitute.For<ILeaveBalanceRepository>();
        var movRepo = Substitute.For<ILeaveBalanceMovementRepository>();
        var uow = Substitute.For<IHrmsUnitOfWork>();
        var staffReader = Substitute.For<IStaffReader>();
        staffRepo.GetByIdAsync(staffB.Id, Arg.Any<CancellationToken>()).Returns(staffB);
        staffReader
            .GetActiveStaffIdForUserAsync(
                _tenantId,
                employeeIdentityId,
                Arg.Any<CancellationToken>()
            )
            .Returns(staffB.Id);
        ltRepo.GetByIdAsync(leaveTypeId, Arg.Any<CancellationToken>()).Returns(leaveType);

        var reqDto = new CreateLeaveRequestRequest(
            _idEncryption.Encrypt(staffB.Id),
            _idEncryption.Encrypt(leaveTypeId),
            new DateOnly(2026, 8, 10),
            new DateOnly(2026, 8, 11),
            2m,
            "Family trip"
        );

        var interactiveOwner = BranchACaller();
        interactiveOwner.Id.Returns(employeeIdentityId);
        interactiveOwner.IsOperationalUser.Returns(true);
        interactiveOwner
            .GetClaim(AccountPrincipalTypes.ClaimName)
            .Returns(AccountPrincipalTypes.User);
        var patOwner = BranchACaller(isPat: true);
        patOwner.Id.Returns(employeeIdentityId);
        patOwner.IsOperationalUser.Returns(true);
        patOwner.GetClaim(AccountPrincipalTypes.ClaimName).Returns(AccountPrincipalTypes.User);
        var branchAManager = BranchACaller();
        branchAManager.Id.Returns(Guid.NewGuid());
        branchAManager.IsOperationalUser.Returns(true);
        branchAManager
            .GetClaim(AccountPrincipalTypes.ClaimName)
            .Returns(AccountPrincipalTypes.User);

        var patSubmit = await new SubmitLeaveRequestCommandHandler(
            reqRepo,
            staffRepo,
            ltRepo,
            uow,
            _idEncryption,
            ids,
            currentUser: patOwner,
            scopeResolver: _branchAResolver,
            staffReader: staffReader
        ).Handle(new SubmitLeaveRequestCommand(reqDto), CancellationToken.None);
        patSubmit.IsFailure.Should().BeTrue();
        patSubmit.Error.Type.Should().Be(ErrorType.Forbidden);

        var crossMgrSubmit = await new SubmitLeaveRequestCommandHandler(
            reqRepo,
            staffRepo,
            ltRepo,
            uow,
            _idEncryption,
            ids,
            currentUser: branchAManager,
            scopeResolver: _branchAResolver,
            staffReader: staffReader
        ).Handle(new SubmitLeaveRequestCommand(reqDto), CancellationToken.None);
        crossMgrSubmit.IsFailure.Should().BeTrue();
        crossMgrSubmit.Error.Type.Should().Be(ErrorType.Forbidden);

        var ownerSubmit = await new SubmitLeaveRequestCommandHandler(
            reqRepo,
            staffRepo,
            ltRepo,
            uow,
            _idEncryption,
            ids,
            currentUser: interactiveOwner,
            scopeResolver: _branchAResolver,
            staffReader: staffReader
        ).Handle(new SubmitLeaveRequestCommand(reqDto), CancellationToken.None);
        ownerSubmit.IsSuccess.Should().BeTrue();

        var existingLeave = new LeaveRequest
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StaffMemberId = staffB.Id,
            LeaveTypeId = leaveTypeId,
            StartDate = new DateOnly(2026, 8, 10),
            EndDate = new DateOnly(2026, 8, 11),
            TotalDays = 2m,
            Status = LeaveRequestStatus.Pending,
        };
        reqRepo.GetByIdAsync(existingLeave.Id, Arg.Any<CancellationToken>()).Returns(existingLeave);
        var encLeaveId = _idEncryption.Encrypt(existingLeave.Id);

        var patCancel = await new CancelLeaveRequestCommandHandler(
            reqRepo,
            staffRepo,
            ltRepo,
            balRepo,
            movRepo,
            uow,
            patOwner,
            _idEncryption,
            ids,
            scopeResolver: _branchAResolver,
            staffReader: staffReader
        ).Handle(new CancelLeaveRequestCommand(encLeaveId, new("PAT try")), CancellationToken.None);
        patCancel.IsFailure.Should().BeTrue();
        patCancel.Error.Type.Should().Be(ErrorType.Forbidden);

        var ownerCancel = await new CancelLeaveRequestCommandHandler(
            reqRepo,
            staffRepo,
            ltRepo,
            balRepo,
            movRepo,
            uow,
            interactiveOwner,
            _idEncryption,
            ids,
            scopeResolver: _branchAResolver,
            staffReader: staffReader
        ).Handle(
            new CancelLeaveRequestCommand(encLeaveId, new("Owner cancel")),
            CancellationToken.None
        );
        ownerCancel.IsSuccess.Should().BeTrue();
    }
}
