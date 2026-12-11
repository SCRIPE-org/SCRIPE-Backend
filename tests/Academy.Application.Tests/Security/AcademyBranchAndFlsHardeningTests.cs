using System.Text;
using System.Text.Json;
using Academy.Application.Abstractions;
using Academy.Application.Commands;
using Academy.Application.DTOs;
using Academy.Application.Policies;
using Academy.Application.Queries;
using Academy.Application.Search;
using Academy.Application.Security;
using Academy.Application.Services;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using Academy.Infrastructure.DataExchange;
using Academy.Infrastructure.Persistence;
using Academy.Infrastructure.Reporting;
using Academy.Infrastructure.Security;
using Academy.Infrastructure.Services;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Personnel;
using Core.Application.Abstractions.Sports;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Core.Application.Security;
using Core.Domain.Enums;
using Core.Domain.Utilities;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Academy.Application.Tests.Security;

public sealed class AcademyBranchAndFlsHardeningTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-1111-1111-1111-111111111111");
    private static readonly Guid TenantB = Guid.Parse("bbbbbbbb-2222-2222-2222-222222222222");
    private static readonly Guid BranchA = Guid.Parse("11111111-aaaa-1111-1111-111111111111");
    private static readonly Guid BranchB = Guid.Parse("22222222-bbbb-2222-2222-222222222222");
    private static readonly Guid FootballSportId = Guid.Parse(
        "11111111-1111-1111-1111-111111111111"
    );

    private static ICurrentUser CreateBackofficeUser(
        Guid tenantId,
        Guid? userId = null,
        IReadOnlyDictionary<string, string>? permissionScopes = null,
        params string[] permissions
    )
    {
        var user = Substitute.For<ICurrentUser>();
        user.Id.Returns(userId ?? Guid.NewGuid());
        user.TenantId.Returns(tenantId);
        user.IsAdmin.Returns(true);
        user.IsAuthenticated.Returns(true);
        user.IsSystemProtectedAdmin.Returns(false);
        user.CanAccessTenant(tenantId).Returns(true);
        user.PermissionScopes.Returns(permissionScopes ?? new Dictionary<string, string>());

        foreach (var permission in permissions)
        {
            user.HasPermission(permission).Returns(true);
            user.HasPermissionForTenant(permission, tenantId).Returns(true);
        }

        return user;
    }

    private static PostgreSqlAcademyDbContext CreateInMemoryDb(ICurrentUser? currentUser = null)
    {
        var options = new DbContextOptionsBuilder<PostgreSqlAcademyDbContext>()
            .UseInMemoryDatabase($"sec-hardening-{Guid.NewGuid():N}")
            .Options;
        return new PostgreSqlAcademyDbContext(
            options,
            new DatabaseOptions { Provider = "PostgreSql", Schema = "academy" },
            currentUser
        );
    }

    private static ILocalizer CreateLocalizer()
    {
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>(), Arg.Any<object>()]
            .Returns(callInfo => $"Localized:{callInfo.ArgAt<string>(0)}");
        localizer[Arg.Any<string>()].Returns(callInfo => $"Localized:{callInfo.ArgAt<string>(0)}");
        return localizer;
    }

    [Fact]
    public async Task TrainingSessionStore_ListAsync_FiltersToAllowedBranchIds_EvenWhenScopeOverrideIsAllBranches()
    {
        var user = CreateBackofficeUser(
            TenantA,
            null,
            new Dictionary<string, string> { [SessionAccessPolicy.View] = "all_branches" },
            SessionAccessPolicy.View,
            SessionAccessPolicy.ViewAll
        );

        await using var db = CreateInMemoryDb(user);
        var branchASessionId = Guid.NewGuid();
        var branchBSessionId = Guid.NewGuid();

        db.TrainingSessions.AddRange(
            NewSession(branchASessionId, TenantA, BranchA, DateTime.UtcNow.AddHours(2)),
            NewSession(branchBSessionId, TenantA, BranchB, DateTime.UtcNow.AddHours(4))
        );
        await db.SaveChangesAsync();

        var store = new TrainingSessionStore(db);
        var scope = SessionAccessPolicy.GetScope(user, SessionAccessPolicy.View);
        scope.AllBranches.Should().BeTrue();

        var page = await store.ListAsync(
            TenantA,
            scope,
            actorStaffId: null,
            new TrainingSessionFilter(),
            allowedBranchIds: new[] { BranchA },
            CancellationToken.None
        );

        page.TotalCount.Should().Be(1);
        page.Items.Should()
            .ContainSingle(item => item.Id == branchASessionId && item.BranchId == BranchA);
    }

    [Fact]
    public async Task TrainingSessionStore_ListAsync_WithEmptyAllowedBranchesAndOwnTenantScope_ReturnsEmptyForUnassignedUser()
    {
        var user = CreateBackofficeUser(
            TenantA,
            null,
            new Dictionary<string, string> { [SessionAccessPolicy.View] = "own_tenant" },
            SessionAccessPolicy.View,
            SessionAccessPolicy.ViewAll
        );

        await using var db = CreateInMemoryDb(user);
        db.TrainingSessions.Add(
            NewSession(Guid.NewGuid(), TenantA, BranchB, DateTime.UtcNow.AddHours(3))
        );
        await db.SaveChangesAsync();

        var store = new TrainingSessionStore(db);
        var scope = SessionAccessPolicy.GetScope(user, SessionAccessPolicy.View);

        var page = await store.ListAsync(
            TenantA,
            scope,
            actorStaffId: null,
            new TrainingSessionFilter(),
            allowedBranchIds: Array.Empty<Guid>(),
            CancellationToken.None
        );

        page.TotalCount.Should().Be(0);
        page.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task SessionAttendanceService_ListAsync_EnforcesScopeResolverAccessibleBranches_EvenWhenScopeOverrideIsOwnTenant()
    {
        var user = CreateBackofficeUser(
            TenantA,
            null,
            new Dictionary<string, string> { [AttendanceAccessPolicy.View] = "own_tenant" },
            AttendanceAccessPolicy.View,
            SessionAccessPolicy.ViewAll
        );

        await using var db = CreateInMemoryDb(user);
        var sessionAId = Guid.NewGuid();
        var sessionBId = Guid.NewGuid();
        db.TrainingSessions.AddRange(
            NewSession(sessionAId, TenantA, BranchA, DateTime.UtcNow.AddHours(2)),
            NewSession(sessionBId, TenantA, BranchB, DateTime.UtcNow.AddHours(4))
        );
        await db.SaveChangesAsync();

        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .GetAccessibleBranchIdsAsync(
                TenantA,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(new[] { BranchA });

        var service = new SessionAttendanceService(
            user,
            Substitute.For<IPersonnelDirectoryReader>(),
            Substitute.For<IDateTimeProvider>(),
            new TrainingSessionStore(db),
            Substitute.For<ISessionAttendanceStore>(),
            Substitute.For<IStringLocalizer<SessionAttendanceService>>(),
            scopeResolver
        );

        var result = await service.ListAsync(new TrainingSessionFilter(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.TotalCount.Should().Be(1);
        result
            .Value.Items.Should()
            .ContainSingle(item => item.Id == sessionAId && item.BranchId == BranchA);
    }

    [Fact]
    public void SessionAccessPolicy_NullScopeOverrideWithViewAll_DoesNotLockOutDirectorAndUnauthenticatedFailsClosed()
    {
        var director = CreateBackofficeUser(
            TenantA,
            null,
            new Dictionary<string, string>(),
            SessionAccessPolicy.View,
            SessionAccessPolicy.ViewAll
        );

        var directorScope = SessionAccessPolicy.GetScope(director, SessionAccessPolicy.View);
        directorScope
            .AssignmentOnly.Should()
            .BeFalse(
                "Null ScopeOverride on a director holding view-all must not mark AssignmentOnly=true"
            );
        directorScope.AssignmentGrantsBranch.Should().BeTrue();

        var missingActorId = Substitute.For<ICurrentUser>();
        missingActorId.Id.Returns((Guid?)null);
        missingActorId.TenantId.Returns(TenantA);
        missingActorId.IsAdmin.Returns(true);
        missingActorId.IsSystemProtectedAdmin.Returns(false);
        missingActorId.HasPermission(SessionAccessPolicy.View).Returns(true);
        missingActorId.HasPermission(SessionAccessPolicy.ViewAll).Returns(true);

        SessionAccessPolicy
            .CanAccess(missingActorId, TenantA, BranchA, SessionAccessPolicy.View, assigned: true)
            .Should()
            .BeFalse("Missing actor identity must fail closed");
    }

    [Fact]
    public async Task TrainingSessionService_GetGroupContextAsync_DeniesUnauthorizedBranchEvenWithCreateAndUpdatePermissions()
    {
        var user = CreateBackofficeUser(
            TenantA,
            permissions: new[]
            {
                SessionAccessPolicy.View,
                SessionAccessPolicy.Create,
                SessionAccessPolicy.Update,
            }
        );

        var groupId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var groupRepo = Substitute.For<IAcademyRepository<TrainingGroup>>();
        var offeringRepo = Substitute.For<IAcademyRepository<ProgramOffering>>();
        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();

        groupRepo
            .GetByIdAsync(groupId, Arg.Any<CancellationToken>())
            .Returns(
                new TrainingGroup
                {
                    Id = groupId,
                    TenantId = TenantA,
                    OfferingId = offeringId,
                    NameEn = "Elite U14",
                    NameAr = "نخبة تحت 14",
                    MaxCapacity = 20,
                }
            );
        offeringRepo
            .GetByIdAsync(offeringId, Arg.Any<CancellationToken>())
            .Returns(
                new ProgramOffering
                {
                    Id = offeringId,
                    TenantId = TenantA,
                    ProgramId = Guid.NewGuid(),
                    BranchId = BranchB,
                    SeasonId = Guid.NewGuid(),
                    NameEn = "Autumn Football",
                    NameAr = "كرة القدم خريف",
                    StartDate = new DateOnly(2026, 9, 1),
                    EndDate = new DateOnly(2026, 12, 1),
                    MaxCapacity = 40,
                }
            );
        scopeResolver
            .CanAccessBranchAsync(
                TenantA,
                BranchB,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var service = new TrainingSessionService(
            user,
            Substitute.For<ITrainingSessionStore>(),
            groupRepo,
            offeringRepo,
            Substitute.For<IAcademyRepository<AcademyProgram>>(),
            Substitute.For<IAcademyRepository<ExternalLocation>>(),
            Substitute.For<IBranchOperationsReader>(),
            Substitute.For<IPersonnelDirectoryReader>(),
            Substitute.For<ISportsCoreContract>(),
            Substitute.For<IStringLocalizer<TrainingSessionService>>(),
            Substitute.For<ISessionLifecycleNotificationService>(),
            scopeResolver
        );

        var result = await service.GetGroupContextAsync(groupId, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
    }

    [Fact]
    public async Task AcademyEntityExistenceChecker_DeniesNullBranchEntitiesWithoutOverride_AndBlocksCrossTenantReads()
    {
        var unprivilegedUser = CreateBackofficeUser(
            TenantA,
            permissions: new[] { "academy-athletes.view" }
        );

        var nullBranchAthleteId = Guid.NewGuid();
        var foreignTenantAthleteId = Guid.NewGuid();
        var branchALocationId = Guid.NewGuid();
        var nullBranchLocationId = Guid.NewGuid();

        var nullBranchAthlete = NewAthlete(nullBranchAthleteId, TenantA, primaryBranchId: null);
        var foreignTenantAthlete = NewAthlete(
            foreignTenantAthleteId,
            TenantB,
            primaryBranchId: BranchB
        );
        var athleteRows = new[] { nullBranchAthlete, foreignTenantAthlete };

        var athleteRepo = Substitute.For<IAcademyRepository<AcademyAthlete>>();
        athleteRepo
            .GetByIdAsync(nullBranchAthleteId, Arg.Any<CancellationToken>())
            .Returns(nullBranchAthlete);
        athleteRepo
            .GetByIdAsync(foreignTenantAthleteId, Arg.Any<CancellationToken>())
            .Returns(foreignTenantAthlete);
        athleteRepo
            .FindAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<AcademyAthlete, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(callInfo =>
            {
                var predicate = callInfo
                    .ArgAt<System.Linq.Expressions.Expression<Func<AcademyAthlete, bool>>>(0)
                    .Compile();
                return athleteRows.Where(predicate).ToList();
            });

        var locationRows = new[]
        {
            new ExternalLocation
            {
                Id = branchALocationId,
                TenantId = TenantA,
                BranchId = BranchA,
                NameEn = "Pitch A",
                NameAr = "ملعب أ",
            },
            new ExternalLocation
            {
                Id = nullBranchLocationId,
                TenantId = TenantA,
                BranchId = null,
                NameEn = "Shared Pitch",
                NameAr = "ملعب مشترك",
            },
        };
        var locationRepo = Substitute.For<IAcademyRepository<ExternalLocation>>();
        locationRepo
            .FindAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<ExternalLocation, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(callInfo =>
            {
                var predicate = callInfo
                    .ArgAt<System.Linq.Expressions.Expression<Func<ExternalLocation, bool>>>(0)
                    .Compile();
                return locationRows.Where(predicate).ToList();
            });

        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .GetAccessibleBranchIdsAsync(
                TenantA,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(new[] { BranchA });

        var checker = new AcademyEntityExistenceChecker(
            Substitute.For<IAcademyRepository<AcademySeason>>(),
            Substitute.For<IAcademyRepository<AcademyProgram>>(),
            Substitute.For<IAcademyRepository<ProgramOffering>>(),
            athleteRepo,
            Substitute.For<IAcademyRepository<AcademyTrial>>(),
            Substitute.For<IAcademyRepository<AcademyEnrollment>>(),
            Substitute.For<IAcademyRepository<TrainingGroup>>(),
            Substitute.For<IAcademyRepository<TrainingSession>>(),
            locationRepo,
            unprivilegedUser,
            scopeResolver
        );

        (await checker.ExistsAsync("academy.athlete", nullBranchAthleteId, TenantA))
            .Should()
            .BeFalse(
                "Null-branch minor media/entity checks must fail closed without branches.scope-override"
            );
        (await checker.ExistsAsync("academy.athlete", foreignTenantAthleteId, TenantA))
            .Should()
            .BeFalse("Cross-tenant athlete existence must fail closed");

        var batchLocations = await checker.ExistsBatchAsync(
            "academy.external-location",
            new[] { branchALocationId, nullBranchLocationId },
            TenantA
        );
        batchLocations.Should().BeEquivalentTo(new[] { branchALocationId });

        var overrideUser = CreateBackofficeUser(
            TenantA,
            permissions: new[] { "academy-athletes.view", "branches.scope-override" }
        );
        var overrideChecker = new AcademyEntityExistenceChecker(
            Substitute.For<IAcademyRepository<AcademySeason>>(),
            Substitute.For<IAcademyRepository<AcademyProgram>>(),
            Substitute.For<IAcademyRepository<ProgramOffering>>(),
            athleteRepo,
            Substitute.For<IAcademyRepository<AcademyTrial>>(),
            Substitute.For<IAcademyRepository<AcademyEnrollment>>(),
            Substitute.For<IAcademyRepository<TrainingGroup>>(),
            Substitute.For<IAcademyRepository<TrainingSession>>(),
            locationRepo,
            overrideUser,
            scopeResolver
        );

        (await overrideChecker.ExistsAsync("academy.athlete", nullBranchAthleteId, TenantA))
            .Should()
            .BeTrue();

        var branchAAthleteId = Guid.NewGuid();
        var dataExchangeAthleteRepo = Substitute.For<IAcademyRepository<AcademyAthlete>>();
        dataExchangeAthleteRepo
            .FindAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<AcademyAthlete, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<AcademyAthlete>
                {
                    NewAthlete(nullBranchAthleteId, TenantA, primaryBranchId: null),
                    NewAthlete(branchAAthleteId, TenantA, primaryBranchId: BranchA),
                }
            );

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption
            .Encrypt(Arg.Any<Guid>())
            .Returns(c => $"enc-{c.Arg<Guid>():N}".Substring(0, 12));
        var restrictedFields = Substitute.For<IRestrictedFieldsResolver>();
        restrictedFields
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));
        var exportQuery = new DataExchangeExportQuery(
            TenantA,
            null,
            null,
            null,
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        );

        var unprivilegedProvider = new AcademyAthleteDataExchangeProvider(
            dataExchangeAthleteRepo,
            Substitute.For<IAcademyUnitOfWork>(),
            Substitute.For<IAthleteNumberGenerator>(),
            Substitute.For<IPartyKernelContract>(),
            Substitute.For<ISportsCoreContract>(),
            Substitute.For<IFeatureChecker>(),
            unprivilegedUser,
            scopeResolver,
            idEncryption,
            restrictedFields
        );
        var unprivilegedRows = new List<IReadOnlyDictionary<string, string?>>();
        await foreach (
            var row in unprivilegedProvider.ExportRowsAsync(exportQuery, CancellationToken.None)
        )
            unprivilegedRows.Add(row);

        unprivilegedRows
            .Should()
            .ContainSingle(r => r["Id"] == idEncryption.Encrypt(branchAAthleteId));

        var overrideProvider = new AcademyAthleteDataExchangeProvider(
            dataExchangeAthleteRepo,
            Substitute.For<IAcademyUnitOfWork>(),
            Substitute.For<IAthleteNumberGenerator>(),
            Substitute.For<IPartyKernelContract>(),
            Substitute.For<ISportsCoreContract>(),
            Substitute.For<IFeatureChecker>(),
            overrideUser,
            scopeResolver,
            idEncryption,
            restrictedFields
        );
        var overrideRows = new List<IReadOnlyDictionary<string, string?>>();
        await foreach (
            var row in overrideProvider.ExportRowsAsync(exportQuery, CancellationToken.None)
        )
            overrideRows.Add(row);

        overrideRows.Should().HaveCount(2);
    }

    [Fact]
    public async Task GetAthleteQr_And_RotateAthleteQr_EnforceBranchIsolation_NullBranchGate_AndEncryptedAudit()
    {
        var user = CreateBackofficeUser(
            TenantA,
            permissions: new[] { "academy-athletes.view", "academy-athletes.update" }
        );

        var nullBranchAthleteId = Guid.NewGuid();
        var branchBAthleteId = Guid.NewGuid();
        var branchAAthleteId = Guid.NewGuid();

        var nullBranchAthlete = NewAthlete(
            nullBranchAthleteId,
            TenantA,
            primaryBranchId: null,
            qrToken: "tok-existing-null-branch"
        );
        var branchBAthlete = NewAthlete(
            branchBAthleteId,
            TenantA,
            primaryBranchId: BranchB,
            qrToken: "tok-branch-b"
        );
        var branchAAthlete = NewAthlete(
            branchAAthleteId,
            TenantA,
            primaryBranchId: BranchA,
            qrToken: "old-token-32bytes"
        );

        var athleteRepo = Substitute.For<IAcademyRepository<AcademyAthlete>>();
        athleteRepo
            .GetByIdAsync(nullBranchAthleteId, Arg.Any<CancellationToken>())
            .Returns(nullBranchAthlete);
        athleteRepo
            .GetByIdAsync(branchBAthleteId, Arg.Any<CancellationToken>())
            .Returns(branchBAthlete);
        athleteRepo
            .GetByIdAsync(branchAAthleteId, Arg.Any<CancellationToken>())
            .Returns(branchAAthlete);

        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .CanAccessBranchAsync(
                TenantA,
                BranchA,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        scopeResolver
            .CanAccessBranchAsync(
                TenantA,
                BranchB,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var guard = Substitute.For<IAcademyAssignmentScopeGuard>();
        guard
            .IsAssignedCoachForAthleteAsync(TenantA, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(false);
        guard.IsAssignmentRestricted("academy-athletes.view").Returns(false);

        var qrGenerator = Substitute.For<IQrCodeGenerator>();
        qrGenerator.GeneratePngDataUri(Arg.Any<string>()).Returns("data:image/png;base64,QUJD");

        var qrQueryHandler = new GetAthleteQrQueryHandler(
            athleteRepo,
            qrGenerator,
            user,
            scopeResolver,
            guard
        );
        var nullBranchQr = await qrQueryHandler.Handle(
            new GetAthleteQrQuery(nullBranchAthleteId),
            CancellationToken.None
        );
        nullBranchQr.IsFailure.Should().BeTrue();
        nullBranchQr.Error.Type.Should().Be(ErrorType.NotFound);
        qrGenerator.DidNotReceive().GeneratePngDataUri(Arg.Any<string>());

        var unitOfWork = Substitute.For<IAcademyUnitOfWork>();
        var auditService = Substitute.For<IAuditService>();
        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.Encrypt(branchAAthleteId).Returns("enc-athlete-a");

        var rotateHandler = new RotateAthleteQrCommandHandler(
            athleteRepo,
            unitOfWork,
            qrGenerator,
            user,
            scopeResolver,
            auditService,
            idEncryption
        );

        var deniedRotate = await rotateHandler.Handle(
            new RotateAthleteQrCommand(branchBAthleteId),
            CancellationToken.None
        );
        deniedRotate.IsFailure.Should().BeTrue();
        deniedRotate.Error.Type.Should().Be(ErrorType.NotFound);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await auditService
            .DidNotReceive()
            .LogSecurityEventAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );

        var cmd = new RotateAthleteQrCommand(branchAAthleteId);
        (cmd is IContainsSecretsInResponse).Should().BeTrue();

        var rotated = await rotateHandler.Handle(cmd, CancellationToken.None);
        rotated.IsSuccess.Should().BeTrue();
        rotated.Value.CardToken.Should().NotBe("old-token-32bytes");
        rotated.Value.CardToken.Length.Should().Be(43);

        await auditService
            .Received(1)
            .LogSecurityEventAsync(
                "ACADEMY_ATHLETE_QR_ROTATED",
                Arg.Is<string>(details =>
                    details.Contains("AthleteId=enc-athlete-a", StringComparison.Ordinal)
                    && !details.Contains(
                        branchAAthleteId.ToString("N"),
                        StringComparison.OrdinalIgnoreCase
                    )
                    && !details.Contains(
                        branchAAthleteId.ToString("D"),
                        StringComparison.OrdinalIgnoreCase
                    )
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task GetAthleteCardQueryHandler_RejectsDisabledTenantOrFeature_AndReturnsNonPiiCardOnly()
    {
        var token = "valid-public-card-token-value";
        var athlete = NewAthlete(Guid.NewGuid(), TenantA, primaryBranchId: BranchA, qrToken: token);
        athlete.NationalId = "1098765432";
        athlete.PhoneNumber = "+966500001111";
        athlete.GuardianPhone = "+966500002222";
        athlete.MedicalNotes = "Peanut allergy";

        var athleteRepo = Substitute.For<IAcademyRepository<AcademyAthlete>>();
        athleteRepo
            .FirstOrDefaultIgnoreFiltersAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<AcademyAthlete, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(athlete);

        var sportsContract = Substitute.For<ISportsCoreContract>();
        sportsContract
            .GetPublicAthleteSportsAsync(
                TenantA,
                athlete.AthleteProfileId,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success<IReadOnlyList<PublicAthleteSportDto>>(
                    new[] { new PublicAthleteSportDto("Football", "كرة القدم", "Futsal", "صالات") }
                )
            );

        var featureChecker = Substitute.For<IFeatureChecker>();
        var tenantResolver = Substitute.For<ITenantInfoResolver>();
        var branchReader = Substitute.For<IBranchOperationsReader>();
        var qrGenerator = Substitute.For<IQrCodeGenerator>();
        const string expectedQrDataUri = "data:image/png;base64,Q0FSRA==";
        var expectedCardUrl = $"/academy/card/{Uri.EscapeDataString(token)}";
        qrGenerator.GeneratePngDataUri(expectedCardUrl, Arg.Any<int>()).Returns(expectedQrDataUri);

        branchReader
            .GetActiveByIdAsync(TenantA, BranchA, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new BranchOperationsSummary(BranchA, TenantA, "Riyadh Main", "Asia/Riyadh")
                )
            );

        tenantResolver
            .GetByIdAsync(TenantA, Arg.Any<CancellationToken>())
            .Returns(
                new TenantBasicInfo(TenantA, "Al Hilal", "HILAL", IsActive: true, IsSuspended: true)
            );
        featureChecker
            .IsEnabledAsync(TenantA, "Academy.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);

        var handler = new GetAthleteCardQueryHandler(
            athleteRepo,
            sportsContract,
            featureChecker,
            tenantResolver,
            branchReader,
            qrGenerator
        );
        var suspendedResult = await handler.Handle(
            new GetAthleteCardQuery(token),
            CancellationToken.None
        );
        suspendedResult.IsFailure.Should().BeTrue();
        suspendedResult.Error.Type.Should().Be(ErrorType.NotFound);

        tenantResolver
            .GetByIdAsync(TenantA, Arg.Any<CancellationToken>())
            .Returns(
                new TenantBasicInfo(
                    TenantA,
                    "Al Hilal",
                    "HILAL",
                    IsActive: true,
                    IsSuspended: false,
                    IsDeleted: false
                )
            );
        featureChecker
            .IsEnabledAsync(TenantA, "Academy.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);

        var disabledFeatureResult = await handler.Handle(
            new GetAthleteCardQuery(token),
            CancellationToken.None
        );
        disabledFeatureResult.IsFailure.Should().BeTrue();
        disabledFeatureResult.Error.Type.Should().Be(ErrorType.NotFound);

        featureChecker
            .IsEnabledAsync(TenantA, "Academy.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        var activeResult = await handler.Handle(
            new GetAthleteCardQuery(token),
            CancellationToken.None
        );
        activeResult.IsSuccess.Should().BeTrue();
        activeResult.Value.Sports.Should().ContainSingle(s => s.SportNameEn == "Football");
        activeResult.Value.QrCodeDataUri.Should().Be(expectedQrDataUri);
        qrGenerator.Received(1).GeneratePngDataUri(expectedCardUrl, Arg.Any<int>());

        var cardPropNames = typeof(AthleteCardDto)
            .GetProperties()
            .Select(p => p.Name)
            .ToHashSet(StringComparer.Ordinal);
        cardPropNames.Should().NotContain("Id");
        cardPropNames.Should().NotContain("AthleteId");
        cardPropNames.Should().NotContain("QrCodeToken");
        cardPropNames.Should().NotContain("NationalId");
        cardPropNames.Should().NotContain("PhoneNumber");
        cardPropNames.Should().NotContain("GuardianPhone");
        cardPropNames.Should().NotContain("MedicalNotes");
    }

    [Fact]
    public async Task AddAthleteSportParticipation_RejectsCrossTenantAthlete_AndForeignBranch()
    {
        var user = CreateBackofficeUser(TenantA, permissions: new[] { "academy-athletes.update" });
        var foreignAthleteId = Guid.NewGuid();
        var branchBAthleteId = Guid.NewGuid();

        var athleteRepo = Substitute.For<IAcademyRepository<AcademyAthlete>>();
        athleteRepo
            .GetByIdAsync(foreignAthleteId, Arg.Any<CancellationToken>())
            .Returns(NewAthlete(foreignAthleteId, TenantB, primaryBranchId: BranchB));
        athleteRepo
            .GetByIdAsync(branchBAthleteId, Arg.Any<CancellationToken>())
            .Returns(NewAthlete(branchBAthleteId, TenantA, primaryBranchId: BranchB));

        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .CanAccessBranchAsync(
                TenantA,
                BranchB,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var sportsContract = Substitute.For<ISportsCoreContract>();
        var handler = new AddAthleteSportParticipationCommandHandler(
            athleteRepo,
            sportsContract,
            user,
            scopeResolver
        );

        var crossTenant = await handler.Handle(
            new AddAthleteSportParticipationCommand(
                foreignAthleteId,
                FootballSportId,
                null,
                "Intermediate"
            ),
            CancellationToken.None
        );
        crossTenant.IsFailure.Should().BeTrue();
        crossTenant.Error.Type.Should().Be(ErrorType.NotFound);

        var foreignBranch = await handler.Handle(
            new AddAthleteSportParticipationCommand(
                branchBAthleteId,
                FootballSportId,
                null,
                "Intermediate"
            ),
            CancellationToken.None
        );
        foreignBranch.IsFailure.Should().BeTrue();
        foreignBranch.Error.Type.Should().Be(ErrorType.NotFound);

        await sportsContract
            .DidNotReceive()
            .AddSportParticipationAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid?>(),
                Arg.Any<string>(),
                Arg.Any<DateOnly>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task GetAthletes_And_SearchGuardians_EnforceBranchScope_PreventBlindOraclePhoneSearch_AndRedactPii()
    {
        var user = CreateBackofficeUser(TenantA, permissions: new[] { "academy-athletes.view" });

        var branchAAthlete = NewAthlete(Guid.NewGuid(), TenantA, primaryBranchId: BranchA);
        branchAAthlete.FirstNameEn = "Tariq";
        branchAAthlete.LastNameEn = "Al-Harbi";
        branchAAthlete.PhoneNumber = "+966555987654";
        branchAAthlete.GuardianPartyId = Guid.NewGuid();
        branchAAthlete.GuardianName = "Faisal Al-Harbi";
        branchAAthlete.GuardianPhone = "+966555123456";
        branchAAthlete.EmergencyContactName = "Nadia Al-Harbi";
        branchAAthlete.EmergencyContactPhone = "+966555222333";
        branchAAthlete.NationalId = "1088889999";
        branchAAthlete.MedicalNotes = "Mild asthma";

        var branchBAthlete = NewAthlete(Guid.NewGuid(), TenantA, primaryBranchId: BranchB);
        branchBAthlete.FirstNameEn = "Tariq";
        branchBAthlete.LastNameEn = "BranchB";
        branchBAthlete.GuardianPartyId = Guid.NewGuid();
        branchBAthlete.GuardianName = "BranchB Guardian";
        branchBAthlete.GuardianPhone = "+966555123456";

        var athleteRepo = Substitute.For<IAcademyRepository<AcademyAthlete>>();
        athleteRepo
            .FindAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<AcademyAthlete, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AcademyAthlete> { branchAAthlete, branchBAthlete });

        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .CanAccessBranchAsync(
                TenantA,
                BranchA,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        scopeResolver
            .CanAccessBranchAsync(
                TenantA,
                BranchB,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(false);
        scopeResolver
            .GetAccessibleBranchIdsAsync(
                TenantA,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(new[] { BranchA });

        var guard = Substitute.For<IAcademyAssignmentScopeGuard>();
        guard.IsAssignmentRestricted("academy-athletes.view").Returns(false);

        var sportsContract = Substitute.For<ISportsCoreContract>();
        sportsContract
            .GetAthleteParticipationsAsync(Arg.Any<Guid>(), TenantA, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success<IReadOnlyList<AthleteSportParticipationDto>>(
                    Array.Empty<AthleteSportParticipationDto>()
                )
            );

        var athletesHandler = new GetAthletesQueryHandler(
            athleteRepo,
            sportsContract,
            user,
            Substitute.For<IAcademyRepository<AcademyEnrollment>>(),
            Substitute.For<IAcademyRepository<ProgramOffering>>(),
            Substitute.For<IAcademyRepository<AcademyProgram>>(),
            scopeResolver,
            guard,
            Substitute.For<IAcademyRepository<GroupMembership>>()
        );

        var branchForbidden = await athletesHandler.Handle(
            new GetAthletesQuery(BranchId: BranchB),
            CancellationToken.None
        );
        branchForbidden.IsFailure.Should().BeTrue();
        branchForbidden.Error.Type.Should().Be(ErrorType.Forbidden);

        var phoneOracleSearch = await athletesHandler.Handle(
            new GetAthletesQuery(Search: "555123456"),
            CancellationToken.None
        );
        phoneOracleSearch.IsSuccess.Should().BeTrue();
        phoneOracleSearch
            .Value.Should()
            .BeEmpty(
                "Callers lacking guardian phone authority must not perform blind-oracle phone searches"
            );

        var nameSearch = await athletesHandler.Handle(
            new GetAthletesQuery(Search: "Tariq"),
            CancellationToken.None
        );
        nameSearch.IsSuccess.Should().BeTrue();
        nameSearch.Value.Should().ContainSingle(a => a.Id == branchAAthlete.Id);
        var dto = nameSearch.Value[0];
        dto.NationalId.Should().BeNull();
        dto.GuardianPhone.Should().BeNull();
        dto.EmergencyContactName.Should().BeNull();
        dto.EmergencyContactPhone.Should().BeNull();
        dto.MedicalNotes.Should().BeNull();
        typeof(AthleteDto).GetProperty("QrCodeToken").Should().BeNull();

        var guardianHandler = new SearchGuardiansQueryHandler(
            athleteRepo,
            user,
            scopeResolver,
            guard,
            Substitute.For<IAcademyRepository<GroupMembership>>()
        );

        var guardianBranchDenied = await guardianHandler.Handle(
            new SearchGuardiansQuery(BranchId: BranchB),
            CancellationToken.None
        );
        guardianBranchDenied.IsFailure.Should().BeTrue();
        guardianBranchDenied.Error.Type.Should().Be(ErrorType.Forbidden);

        var guardianPhoneOracle = await guardianHandler.Handle(
            new SearchGuardiansQuery(Query: "555123456"),
            CancellationToken.None
        );
        guardianPhoneOracle.IsSuccess.Should().BeTrue();
        guardianPhoneOracle
            .Value.Should()
            .BeEmpty("SearchGuardians must prevent blind-oracle guardian phone queries");
    }

    [Fact]
    public async Task Offerings_Locations_Overview_And_IntakeQuotas_EnforceBranchScope_AndNumericLimits()
    {
        var user = CreateBackofficeUser(
            TenantA,
            permissions: new[]
            {
                "academy-offerings.view",
                "academy-locations.view",
                "academy-locations.create",
                "academy-athletes.create",
                "academy-overview.view",
            }
        );
        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .CanAccessBranchAsync(
                TenantA,
                BranchA,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        scopeResolver
            .CanAccessBranchAsync(
                TenantA,
                BranchB,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(false);
        scopeResolver
            .GetAccessibleBranchIdsAsync(
                TenantA,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(new[] { BranchA });

        var offeringsHandler = new GetProgramOfferingsQueryHandler(
            Substitute.For<IAcademyRepository<ProgramOffering>>(),
            user,
            scopeResolver
        );
        (
            await offeringsHandler.Handle(
                new GetProgramOfferingsQuery(BranchId: BranchB),
                CancellationToken.None
            )
        )
            .Error.Type.Should()
            .Be(ErrorType.Forbidden);

        var getLocationsHandler = new GetExternalLocationsQueryHandler(
            Substitute.For<IAcademyRepository<ExternalLocation>>(),
            user,
            scopeResolver
        );
        (
            await getLocationsHandler.Handle(
                new GetExternalLocationsQuery(BranchId: BranchB),
                CancellationToken.None
            )
        )
            .Error.Type.Should()
            .Be(ErrorType.Forbidden);

        var createLocationHandler = new CreateExternalLocationCommandHandler(
            Substitute.For<IAcademyRepository<ExternalLocation>>(),
            Substitute.For<IAcademyUnitOfWork>(),
            user,
            CreateLocalizer(),
            scopeResolver
        );
        (
            await createLocationHandler.Handle(
                new CreateExternalLocationCommand(
                    BranchId: null,
                    "Shared Hub",
                    "مركز مشترك",
                    null,
                    null,
                    null,
                    null
                ),
                CancellationToken.None
            )
        )
            .Error.Type.Should()
            .Be(ErrorType.Forbidden);
        (
            await createLocationHandler.Handle(
                new CreateExternalLocationCommand(
                    BranchId: BranchB,
                    "Branch B Hub",
                    "مركز ب",
                    null,
                    null,
                    null,
                    null
                ),
                CancellationToken.None
            )
        )
            .Error.Type.Should()
            .Be(ErrorType.Forbidden);

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .GetLimitAsync(TenantA, "Academy.MaxAthletes", Arg.Any<CancellationToken>())
            .Returns(2);
        featureChecker
            .GetLimitAsync(TenantA, "Academy.MaxPrograms", Arg.Any<CancellationToken>())
            .Returns(10);
        featureChecker
            .GetLimitAsync(TenantA, "Academy.MaxTrainingGroups", Arg.Any<CancellationToken>())
            .Returns(25);

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.Encrypt(TenantA).Returns("enc-tenant-a");

        var overviewHandler = new GetAcademyOverviewQueryHandler(
            Substitute.For<IAcademyRepository<AcademyProgram>>(),
            Substitute.For<IAcademyRepository<ProgramOffering>>(),
            user,
            CreateLocalizer(),
            Substitute.For<IAcademyRepository<AcademyEnrollment>>(),
            Substitute.For<IAcademyRepository<AcademyTrial>>(),
            featureChecker,
            scopeResolver,
            idEncryption,
            Substitute.For<IAcademyAssignmentScopeGuard>()
        );

        var overview = await overviewHandler.Handle(
            new GetAcademyOverviewQuery(),
            CancellationToken.None
        );
        overview.IsSuccess.Should().BeTrue();
        overview.Value.IsEnabled.Should().BeTrue();
        overview.Value.MaxAthletes.Should().Be(2);
        overview.Value.MaxPrograms.Should().Be(10);
        overview.Value.MaxTrainingGroups.Should().Be(25);
        overview.Value.TenantId.Should().Be("enc-tenant-a");

        var athleteRepo = Substitute.For<IAcademyRepository<AcademyAthlete>>();
        athleteRepo
            .CountAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<AcademyAthlete, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(2);

        var adultHandler = new RegisterAdultAthleteCommandHandler(
            athleteRepo,
            Substitute.For<IAcademyUnitOfWork>(),
            Substitute.For<ISportsCoreContract>(),
            Substitute.For<IPartyKernelContract>(),
            Substitute.For<IAthleteNumberGenerator>(),
            user,
            featureChecker,
            scopeResolver,
            Substitute.For<ITenantInfoResolver>()
        );

        var quotaResult = await adultHandler.Handle(
            new RegisterAdultAthleteCommand(
                BranchA,
                "Salem",
                "Al-Mutairi",
                "سالم",
                "المطيري",
                new DateOnly(1998, 5, 10),
                "Male",
                null,
                "+966555000111",
                null,
                null,
                true,
                null
            ),
            CancellationToken.None
        );

        quotaResult.IsFailure.Should().BeTrue();
        quotaResult.Error.Type.Should().Be(ErrorType.Conflict);
        quotaResult.Error.Code.Should().Be("Academy.MaxAthletesQuotaExceeded");
    }

    [Fact]
    public async Task FieldRestrictionEnforcementBehavior_And_AllFourNestedWrapperHandlers_RejectRestrictedWrites()
    {
        var restrictedFieldsResolver = Substitute.For<IRestrictedFieldsResolver>();
        restrictedFieldsResolver
            .GetRestrictedFieldsAsync("academy-athletes", Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(
                    new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "PhoneNumber" }
                )
            );
        restrictedFieldsResolver
            .GetRestrictedFieldsAsync("academy-sessions", Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(
                    new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "ObjectivesEn" }
                )
            );
        restrictedFieldsResolver
            .GetRestrictedFieldsAsync("academy-attendance", Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Reason" })
            );

        var localizer = CreateLocalizer();
        var behavior = new FieldRestrictionEnforcementBehavior<
            RegisterAdultAthleteCommand,
            Result<AthleteDto>
        >(restrictedFieldsResolver, localizer);

        var handlerInvoked = false;
        var directResult = await behavior.Handle(
            new RegisterAdultAthleteCommand(
                BranchA,
                "Fahad",
                "Nasser",
                "فهد",
                "ناصر",
                new DateOnly(1999, 2, 1),
                "Male",
                null,
                "+966555888999",
                null,
                null,
                true,
                null
            ),
            () =>
            {
                handlerInvoked = true;
                return Task.FromResult(
                    Result.Failure<AthleteDto>(Error.Problem("Should not execute"))
                );
            },
            CancellationToken.None
        );

        handlerInvoked.Should().BeFalse();
        directResult.IsFailure.Should().BeTrue();
        directResult.Error.Type.Should().Be(ErrorType.Forbidden);
        directResult.Error.Code.Should().Be(ErrorCodes.FieldRestricted);
        directResult.Error.Message.Should().NotContain("PhoneNumber");
        directResult.Error.Message.Should().NotContain("+966555888999");

        var user = CreateBackofficeUser(
            TenantA,
            permissions: new[]
            {
                SessionAccessPolicy.Create,
                SessionAccessPolicy.Update,
                AttendanceAccessPolicy.Record,
                AttendanceAccessPolicy.Override,
            }
        );
        var sessionStore = Substitute.For<ITrainingSessionStore>();
        var groupRepo = Substitute.For<IAcademyRepository<TrainingGroup>>();
        var sessionService = new TrainingSessionService(
            user,
            sessionStore,
            groupRepo,
            Substitute.For<IAcademyRepository<ProgramOffering>>(),
            Substitute.For<IAcademyRepository<AcademyProgram>>(),
            Substitute.For<IAcademyRepository<ExternalLocation>>(),
            Substitute.For<IBranchOperationsReader>(),
            Substitute.For<IPersonnelDirectoryReader>(),
            Substitute.For<ISportsCoreContract>(),
            Substitute.For<IStringLocalizer<TrainingSessionService>>(),
            Substitute.For<ISessionLifecycleNotificationService>(),
            Substitute.For<IOperationalScopeAccessResolver>()
        );

        var sessionHandler = new TrainingSessionCommandHandler(
            sessionService,
            user,
            restrictedFieldsResolver,
            localizer
        );
        var restrictedSchedule = new TrainingSessionSchedule(
            Guid.NewGuid(),
            DateTime.UtcNow.AddHours(2),
            DateTime.UtcNow.AddHours(3),
            "Asia/Riyadh",
            ObjectivesEn: "Restricted tactical plan",
            ObjectivesAr: null,
            TrainingSessionLocationMode.InternalVenue,
            null,
            null,
            null,
            null,
            null
        );

        var createSessionResult = await sessionHandler.Handle(
            new CreateTrainingSessionCommand(restrictedSchedule),
            CancellationToken.None
        );
        createSessionResult.IsFailure.Should().BeTrue();
        createSessionResult.Error.Code.Should().Be(ErrorCodes.FieldRestricted);

        var rescheduleResult = await sessionHandler.Handle(
            new RescheduleTrainingSessionCommand(Guid.NewGuid(), restrictedSchedule),
            CancellationToken.None
        );
        rescheduleResult.IsFailure.Should().BeTrue();
        rescheduleResult.Error.Code.Should().Be(ErrorCodes.FieldRestricted);

        await groupRepo.DidNotReceive().GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());

        var attendanceStore = Substitute.For<ISessionAttendanceStore>();
        var attendanceService = new SessionAttendanceService(
            user,
            Substitute.For<IPersonnelDirectoryReader>(),
            Substitute.For<IDateTimeProvider>(),
            sessionStore,
            attendanceStore,
            Substitute.For<IStringLocalizer<SessionAttendanceService>>(),
            Substitute.For<IOperationalScopeAccessResolver>()
        );

        var recordHandler = new RecordSessionAttendanceCommandHandler(
            attendanceService,
            user,
            restrictedFieldsResolver,
            localizer
        );
        var recordResult = await recordHandler.Handle(
            new RecordSessionAttendanceCommand(
                Guid.NewGuid(),
                new BulkAttendanceRequest(
                    "v1",
                    new[]
                    {
                        new AttendanceEntry(Guid.NewGuid(), "Present", null),
                        new AttendanceEntry(Guid.NewGuid(), "Absent", "Restricted medical reason"),
                    }
                )
            ),
            CancellationToken.None
        );
        recordResult.IsFailure.Should().BeTrue();
        recordResult.Error.Code.Should().Be(ErrorCodes.FieldRestricted);

        var correctHandler = new CorrectSessionAttendanceCommandHandler(
            attendanceService,
            user,
            restrictedFieldsResolver,
            localizer
        );
        var correctResult = await correctHandler.Handle(
            new CorrectSessionAttendanceCommand(
                Guid.NewGuid(),
                Guid.NewGuid(),
                new CorrectAttendanceRequest(
                    "v1",
                    "s1",
                    "Excused",
                    "Restricted reason update",
                    "Coach correction"
                )
            ),
            CancellationToken.None
        );
        correctResult.IsFailure.Should().BeTrue();
        correctResult.Error.Code.Should().Be(ErrorCodes.FieldRestricted);

        await sessionStore
            .DidNotReceive()
            .FindAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task YouthSafeguarding_EnforcesAuditFailClosed_CanonicalDsrPerm_AgeMinValue_Evaluator_AndGroupRosterRedaction()
    {
        AgePolicy
            .ExactAge((DateOnly?)DateOnly.MinValue, new DateOnly(2026, 11, 29))
            .Should()
            .BeNull();
        YouthSafeguardingPolicy
            .IsMinorByDateOfBirth(DateOnly.MinValue, new DateOnly(2026, 11, 29))
            .Should()
            .BeFalse();

        var athlete = new YouthAthleteRecord(
            Guid.NewGuid(),
            "Omar Al-Qahtani",
            new DateOnly(2014, 6, 1),
            "9",
            "Active",
            NationalId: "1099887766",
            MedicalNotes: "Asthma inhaler",
            GuardianName: "Khalid Al-Qahtani",
            GuardianPhone: "+966555010203",
            EmergencyContactName: "Sara Al-Qahtani",
            EmergencyContactPhone: "+966555090807"
        );

        var legacyPhantomUser = CreateBackofficeUser(
            TenantA,
            permissions: new[]
            {
                "compliance.dsr.view",
                "party.people.manage-pii",
                "academy-athletes.view",
            }
        );

        var phantomView = YouthSafeguardingPolicy.SanitizeForUser(
            athlete,
            legacyPhantomUser,
            TenantA
        );
        phantomView
            .NationalId.Should()
            .BeNull(
                "Dotted compliance.dsr.view and party.people.manage-pii must NOT unlock NationalId"
            );
        phantomView.GuardianPhone.Should().BeNull();
        phantomView.EmergencyContactName.Should().BeNull();
        phantomView.EmergencyContactPhone.Should().BeNull();

        var noAuditOverrideFailClosed = await YouthSafeguardingPolicy.SanitizeForUserAsync(
            athlete,
            CreatePlatformAdminUser(TenantA),
            TenantA,
            auditService: null,
            hasAuditedPlatformOverride: true
        );
        noAuditOverrideFailClosed
            .NationalId.Should()
            .BeNull("Platform override without IAuditService must fail closed");
        noAuditOverrideFailClosed.GuardianPhone.Should().BeNull();
        noAuditOverrideFailClosed.EmergencyContactPhone.Should().BeNull();

        var auditService = Substitute.For<IAuditService>();
        var adminOverrideDenied = await YouthSafeguardingPolicy.SanitizeForUserAsync(
            athlete,
            legacyPhantomUser,
            TenantA,
            auditService,
            hasAuditedPlatformOverride: true
        );
        adminOverrideDenied
            .NationalId.Should()
            .BeNull(
                "Tenant backoffice admin without IsSystemProtectedAdmin must not trigger platform override"
            );
        await auditService
            .DidNotReceive()
            .LogSecurityEventAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );

        var auditedOverrideSuccess = await YouthSafeguardingPolicy.SanitizeForUserAsync(
            athlete,
            CreatePlatformAdminUser(TenantA),
            TenantA,
            auditService,
            hasAuditedPlatformOverride: true
        );
        auditedOverrideSuccess.NationalId.Should().Be("1099887766");
        auditedOverrideSuccess.GuardianPhone.Should().Be("+966555010203");
        auditedOverrideSuccess.EmergencyContactPhone.Should().Be("+966555090807");
        await auditService
            .Received(1)
            .LogSecurityEventAsync(
                "ACADEMY_SAFEGUARDING_PLATFORM_OVERRIDE",
                Arg.Is<string>(s =>
                    s.Contains($"AthleteId={athlete.AthleteId}", StringComparison.Ordinal)
                ),
                Arg.Any<CancellationToken>()
            );

        var guard = Substitute.For<IAcademyAssignmentScopeGuard>();
        guard
            .IsAssignedCoachForAthleteAsync(
                TenantA,
                athlete.AthleteId,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        var evaluator = new AcademyYouthSafeguardingFieldEvaluator(
            CreateBackofficeUser(TenantA, permissions: new[] { "academy-attendance.record" }),
            guard
        );
        evaluator
            .CanEvaluate(
                new FieldRestrictionContext("academy-athletes", TenantA, athlete.AthleteId)
            )
            .Should()
            .BeTrue();
        evaluator
            .CanEvaluate(new FieldRestrictionContext("crm-leads", TenantA, athlete.AthleteId))
            .Should()
            .BeFalse();

        var coachRestricted = await evaluator.GetRestrictedFieldsAsync(
            new FieldRestrictionContext(
                "academy-athletes",
                TenantA,
                athlete.AthleteId,
                Attributes: new Dictionary<string, string> { ["emergencyCarePurpose"] = "true" }
            )
        );
        coachRestricted.Should().Contain("NationalId");
        coachRestricted.Should().NotContain("GuardianPhone");
        coachRestricted.Should().NotContain("EmergencyContactPhone");
        coachRestricted.Should().NotContain("MedicalNotes");

        var groupViewer = CreateBackofficeUser(
            TenantA,
            permissions: new[] { "academy-groups.view" }
        );
        var groupId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var enrollmentId = Guid.NewGuid();

        var groupRepo = Substitute.For<IAcademyRepository<TrainingGroup>>();
        groupRepo
            .GetByIdAsync(groupId, Arg.Any<CancellationToken>())
            .Returns(
                new TrainingGroup
                {
                    Id = groupId,
                    TenantId = TenantA,
                    OfferingId = offeringId,
                    NameEn = "U12 Squad",
                    NameAr = "تحت 12",
                    MaxCapacity = 20,
                }
            );
        var offeringRepo = Substitute.For<IAcademyRepository<ProgramOffering>>();
        offeringRepo
            .GetByIdAsync(offeringId, Arg.Any<CancellationToken>())
            .Returns(
                new ProgramOffering
                {
                    Id = offeringId,
                    TenantId = TenantA,
                    BranchId = BranchA,
                    ProgramId = Guid.NewGuid(),
                    SeasonId = Guid.NewGuid(),
                    NameEn = "Spring",
                    NameAr = "ربيع",
                    StartDate = new DateOnly(2026, 3, 1),
                    EndDate = new DateOnly(2026, 5, 1),
                    MaxCapacity = 20,
                }
            );
        var membershipRepo = Substitute.For<IAcademyRepository<GroupMembership>>();
        membershipRepo
            .FindAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<GroupMembership, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<GroupMembership>
                {
                    new()
                    {
                        Id = Guid.NewGuid(),
                        TenantId = TenantA,
                        GroupId = groupId,
                        AthleteId = athlete.AthleteId,
                        EnrollmentId = enrollmentId,
                        StartDate = new DateOnly(2026, 3, 2),
                        Status = GroupMembershipStatus.Active,
                    },
                }
            );

        var athleteEntity = NewAthlete(athlete.AthleteId, TenantA, primaryBranchId: BranchA);
        athleteEntity.DateOfBirth = athlete.DateOfBirth;
        athleteEntity.GuardianName = athlete.GuardianName;
        athleteEntity.GuardianPhone = athlete.GuardianPhone;
        athleteEntity.EmergencyContactName = athlete.EmergencyContactName;
        athleteEntity.EmergencyContactPhone = athlete.EmergencyContactPhone;
        var athleteRepo = Substitute.For<IAcademyRepository<AcademyAthlete>>();
        athleteRepo
            .GetByIdAsync(athlete.AthleteId, Arg.Any<CancellationToken>())
            .Returns(athleteEntity);

        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .CanAccessBranchAsync(
                TenantA,
                BranchA,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        var groupGuard = Substitute.For<IAcademyAssignmentScopeGuard>();
        groupGuard.IsAssignmentRestricted("academy-groups.view").Returns(false);
        groupGuard
            .IsAssignedCoachForGroupAsync(TenantA, groupId, Arg.Any<CancellationToken>())
            .Returns(false);

        var restrictedResolver = Substitute.For<IRestrictedFieldsResolver>();
        restrictedResolver
            .GetRestrictedFieldsAsync("academy-athletes", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        var rosterHandler = new GetGroupRosterQueryHandler(
            groupRepo,
            membershipRepo,
            Substitute.For<IAcademyRepository<AcademyEnrollment>>(),
            athleteRepo,
            offeringRepo,
            groupViewer,
            scopeResolver,
            groupGuard,
            restrictedResolver
        );

        var roster = await rosterHandler.Handle(
            new GetGroupRosterQuery(groupId),
            CancellationToken.None
        );
        roster.IsSuccess.Should().BeTrue();
        roster.Value.Should().ContainSingle();
        roster
            .Value[0]
            .DateOfBirth.Should()
            .BeNull(
                "Group viewer without athletes/safeguarding/assignment cannot inspect DateOfBirth"
            );
        roster.Value[0].EmergencyPhone.Should().BeNull();
        roster.Value[0].EmergencyContactName.Should().BeNull();
        roster.Value[0].EmergencyContactPhone.Should().BeNull();
        roster.Value[0].GuardianNameEn.Should().Be("Khalid Al-Qahtani");
    }

    [Fact]
    public async Task ExportOperationalData_EnforcesDatasetAllowlist_PerDatasetPbac_CsvNeutralization_AndEncryptedIds()
    {
        var enrollmentOnlyUser = CreateBackofficeUser(
            TenantA,
            permissions: new[] { "academy-enrollments.view" }
        );
        var offeringId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();

        var offeringRepo = Substitute.For<IAcademyRepository<ProgramOffering>>();
        offeringRepo
            .FindAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<ProgramOffering, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<ProgramOffering>
                {
                    new()
                    {
                        Id = offeringId,
                        TenantId = TenantA,
                        ProgramId = Guid.NewGuid(),
                        BranchId = BranchA,
                        SeasonId = Guid.NewGuid(),
                        NameEn = "Football Camp",
                        NameAr = "معسكر",
                        StartDate = new DateOnly(2026, 6, 1),
                        EndDate = new DateOnly(2026, 8, 1),
                        MaxCapacity = 30,
                    },
                }
            );

        var athlete = NewAthlete(athleteId, TenantA, primaryBranchId: BranchA);
        athlete.FirstNameEn = "\u202E=CMD|' /C calc'!A0";
        athlete.LastNameEn = "Test";
        athlete.NationalId = "1011223344";
        athlete.GuardianPhone = "+966555444333";

        var athleteRepo = Substitute.For<IAcademyRepository<AcademyAthlete>>();
        athleteRepo
            .FindAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<AcademyAthlete, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AcademyAthlete> { athlete });

        var enrollmentRepo = Substitute.For<IAcademyRepository<AcademyEnrollment>>();
        enrollmentRepo
            .FindAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<AcademyEnrollment, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<AcademyEnrollment>
                {
                    new()
                    {
                        Id = Guid.NewGuid(),
                        TenantId = TenantA,
                        AthleteId = athleteId,
                        OfferingId = offeringId,
                    },
                }
            );

        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .GetAccessibleBranchIdsAsync(
                TenantA,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(new[] { BranchA });

        var guard = Substitute.For<IAcademyAssignmentScopeGuard>();
        guard.IsAssignmentRestricted(Arg.Any<string>(), Arg.Any<string>()).Returns(false);

        var restrictedResolver = Substitute.For<IRestrictedFieldsResolver>();
        restrictedResolver
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(
                    new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "dateOfBirth" }
                )
            );

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption
            .Encrypt(Arg.Any<Guid>())
            .Returns(callInfo => $"enc-{callInfo.Arg<Guid>():N}".Substring(0, 12));

        var provider = new AcademyOperationalReportDatasetProvider(
            enrollmentRepo,
            offeringRepo,
            Substitute.For<IAcademyRepository<AcademyProgram>>(),
            athleteRepo,
            Substitute.For<IAcademyRepository<TrainingGroup>>(),
            Substitute.For<IAcademyRepository<GroupMembership>>(),
            Substitute.For<IAcademyRepository<AcademyTrial>>(),
            enrollmentOnlyUser,
            scopeResolver,
            guard,
            restrictedResolver,
            idEncryption
        );

        var invalidDataset = await provider.BuildAsync(
            "payments",
            null,
            null,
            null,
            "en",
            Core.Application.Documents.DocumentFormat.Csv,
            CancellationToken.None
        );
        invalidDataset.IsFailure.Should().BeTrue();
        invalidDataset.Error.Type.Should().Be(ErrorType.Validation);
        invalidDataset.Error.Code.Should().Be("Academy.Export.InvalidDataset");

        var unauthorizedAthletesExport = await provider.BuildAsync(
            "athletes",
            null,
            null,
            null,
            "en",
            Core.Application.Documents.DocumentFormat.Csv,
            CancellationToken.None
        );
        unauthorizedAthletesExport.IsFailure.Should().BeTrue();
        unauthorizedAthletesExport.Error.Type.Should().Be(ErrorType.Forbidden);

        var athleteViewer = CreateBackofficeUser(
            TenantA,
            permissions: new[] { "academy-athletes.view" }
        );
        var authorizedProvider = new AcademyOperationalReportDatasetProvider(
            enrollmentRepo,
            offeringRepo,
            Substitute.For<IAcademyRepository<AcademyProgram>>(),
            athleteRepo,
            Substitute.For<IAcademyRepository<TrainingGroup>>(),
            Substitute.For<IAcademyRepository<GroupMembership>>(),
            Substitute.For<IAcademyRepository<AcademyTrial>>(),
            athleteViewer,
            scopeResolver,
            guard,
            restrictedResolver,
            idEncryption
        );

        var datasetResult = await authorizedProvider.BuildAsync(
            "athletes",
            null,
            null,
            null,
            "en",
            Core.Application.Documents.DocumentFormat.Csv,
            CancellationToken.None
        );
        datasetResult.IsSuccess.Should().BeTrue();
        var renderer = new Core.Infrastructure.Documents.DocumentRenderEngine(
            new Core.Infrastructure.Documents.QuestPdfDocumentRenderer(),
            new Core.Infrastructure.DataExchange.SpreadsheetStreamEngine()
        );
        var renderedCsv = await renderer.RenderReportAsync(
            datasetResult.Value,
            Core.Application.Documents.DocumentBrandContext.CreateScripeDefault(),
            Core.Application.Documents.DocumentFormat.Csv,
            CancellationToken.None
        );
        var csv = Encoding.UTF8.GetString(renderedCsv.Content);
        csv.Should().Contain("'=CMD|' /C calc'!A0");
        csv.Should().Contain("[REDACTED]");
        csv.Should().NotContain("\u202E");
        csv.Should().NotContain(athleteId.ToString("D"));
        csv.Should().NotContain("1011223344");
        csv.Should().NotContain("+966555444333");
    }

    [Fact]
    public async Task SessionLifecycleNotificationService_FailsClosedOnNullSecurityDeps_AndSuppressesInactiveTenants()
    {
        await using var db = CreateInMemoryDb();
        var notificationService = Substitute.For<INotificationService>();
        var staffReader = Substitute.For<IPersonnelDirectoryReader>();
        var adminReader = Substitute.For<IAdminReader>();
        var logger = Substitute.For<ILogger<SessionLifecycleNotificationService>>();
        var idEncryption = Substitute.For<IIdEncryptionService>();
        var tenantResolver = Substitute.For<ITenantInfoResolver>();

        Assert.Throws<ArgumentNullException>(() =>
            new SessionLifecycleNotificationService(
                db,
                notificationService,
                staffReader,
                adminReader,
                logger,
                null!,
                tenantResolver
            )
        );
        Assert.Throws<ArgumentNullException>(() =>
            new SessionLifecycleNotificationService(
                db,
                notificationService,
                staffReader,
                adminReader,
                logger,
                idEncryption,
                null!
            )
        );

        var now = new DateTime(2026, 11, 29, 12, 0, 0, DateTimeKind.Utc);
        var suspendedSessionId = Guid.NewGuid();
        var activeSessionId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        var adminUserId = Guid.NewGuid();

        db.TrainingSessions.AddRange(
            new TrainingSession
            {
                Id = suspendedSessionId,
                TenantId = TenantB,
                GroupId = groupId,
                OfferingId = Guid.NewGuid(),
                BranchId = BranchB,
                GroupNameEn = "Suspended Group",
                GroupNameAr = "مجموعة موقوفة",
                OfferingNameEn = "Off B",
                OfferingNameAr = "ب",
                StartUtc = now.AddMinutes(10),
                EndUtc = now.AddMinutes(70),
                TimeZoneId = "Asia/Riyadh",
                OccurrenceDate = new DateOnly(2026, 11, 29),
            },
            new TrainingSession
            {
                Id = activeSessionId,
                TenantId = TenantA,
                GroupId = groupId,
                OfferingId = Guid.NewGuid(),
                BranchId = BranchA,
                GroupNameEn = "Active Group",
                GroupNameAr = "مجموعة نشطة",
                OfferingNameEn = "Off A",
                OfferingNameAr = "أ",
                StartUtc = now.AddMinutes(10),
                EndUtc = now.AddMinutes(70),
                TimeZoneId = "Asia/Riyadh",
                OccurrenceDate = new DateOnly(2026, 11, 29),
            }
        );
        await db.SaveChangesAsync();

        tenantResolver
            .GetByIdAsync(TenantB, Arg.Any<CancellationToken>())
            .Returns(
                new TenantBasicInfo(TenantB, "Suspended", "SUSP", IsActive: true, IsSuspended: true)
            );
        tenantResolver
            .GetByIdAsync(TenantA, Arg.Any<CancellationToken>())
            .Returns(
                new TenantBasicInfo(
                    TenantA,
                    "Active",
                    "ACT",
                    IsActive: true,
                    IsSuspended: false,
                    IsDeleted: false
                )
            );

        idEncryption.Encrypt(activeSessionId).Returns("enc-session-active");
        idEncryption.Encrypt(groupId).Returns("enc-group-active");
        idEncryption.Encrypt(BranchA).Returns("enc-branch-active");

        adminReader
            .GetAdminsWithPermissionAsync(
                TenantA,
                "academy-sessions.view",
                BranchA,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new[]
                {
                    new AdminSummary(adminUserId, TenantA, "director", "dir@academy.test", "en"),
                }
            );
        adminReader
            .GetAdminsWithPermissionAsync(
                TenantB,
                "academy-sessions.view",
                BranchB,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new[] { new AdminSummary(Guid.NewGuid(), TenantB, "bdir", "b@academy.test", "en") }
            );

        var service = new SessionLifecycleNotificationService(
            db,
            notificationService,
            staffReader,
            adminReader,
            logger,
            idEncryption,
            tenantResolver
        );

        var dispatched = await service.ProcessDueRemindersAsync(now, CancellationToken.None);
        dispatched.Should().Be(1);

        await notificationService
            .DidNotReceive()
            .SendAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<NotificationType>(),
                Arg.Any<NotificationTarget>(),
                Arg.Any<Guid?>(),
                TenantB,
                Arg.Any<NotificationCategory>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>()
            );

        await notificationService
            .Received(1)
            .SendAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                NotificationType.Info,
                NotificationTarget.User,
                adminUserId,
                TenantA,
                NotificationCategory.Activity,
                "/academy/sessions/enc-session-active",
                Arg.Is<string>(meta =>
                    meta.Contains("enc-session-active", StringComparison.Ordinal)
                    && !meta.Contains(
                        activeSessionId.ToString("D"),
                        StringComparison.OrdinalIgnoreCase
                    )
                    && !meta.Contains("titleEn", StringComparison.OrdinalIgnoreCase)
                    && !meta.Contains("bodyAr", StringComparison.OrdinalIgnoreCase)
                ),
                Arg.Any<CancellationToken>(),
                Arg.Any<string>(),
                Arg.Is<string>(t => t.Length > 0),
                Arg.Is<string>(t => t.Length > 0),
                Arg.Is<string>(b => b.Length > 0),
                Arg.Is<string>(b => b.Length > 0)
            );
    }

    [Fact]
    public async Task FinanceOperator_WithOmittedPermissionScopes_ReadsScopedCommercialAndOverviewData_WhileAthletesExportRetainsViewAllGuard()
    {
        var financePermissions = AcademyRoleTemplateCatalog.RolePermissions[
            AcademyRoleTemplateCatalog.FinanceOperator
        ];
        var financeUser = CreateBackofficeUser(
            TenantA,
            Guid.NewGuid(),
            new Dictionary<string, string>(),
            financePermissions.ToArray()
        );

        await using var db = CreateInMemoryDb(financeUser);
        var seasonId = Guid.NewGuid();
        var programId = Guid.NewGuid();
        var offeringAId = Guid.NewGuid();
        var offeringBId = Guid.NewGuid();
        var athleteAId = Guid.NewGuid();
        var athleteBId = Guid.NewGuid();
        var enrollmentAId = Guid.NewGuid();
        var enrollmentBId = Guid.NewGuid();

        db.Seasons.Add(
            new AcademySeason
            {
                Id = seasonId,
                TenantId = TenantA,
                NameEn = "2026 Season",
                NameAr = "موسم 2026",
                StartDate = new DateOnly(2026, 9, 1),
                EndDate = new DateOnly(2027, 5, 31),
                Status = SeasonStatus.Active,
            }
        );
        db.Programs.Add(
            new AcademyProgram
            {
                Id = programId,
                TenantId = TenantA,
                SportId = FootballSportId,
                Code = "FB-ACADEMY",
                NameEn = "Football Academy",
                NameAr = "أكاديمية كرة القدم",
                MinAge = 8,
                MaxAge = 16,
                Status = ProgramStatus.Published,
            }
        );
        db.Offerings.AddRange(
            new ProgramOffering
            {
                Id = offeringAId,
                TenantId = TenantA,
                ProgramId = programId,
                BranchId = BranchA,
                SeasonId = seasonId,
                NameEn = "Riyadh U14",
                NameAr = "الرياض تحت 14",
                StartDate = new DateOnly(2026, 9, 1),
                EndDate = new DateOnly(2026, 12, 31),
                MaxCapacity = 30,
                Status = OfferingStatus.OpenForEnrollment,
            },
            new ProgramOffering
            {
                Id = offeringBId,
                TenantId = TenantA,
                ProgramId = programId,
                BranchId = BranchB,
                SeasonId = seasonId,
                NameEn = "Jeddah U14",
                NameAr = "جدة تحت 14",
                StartDate = new DateOnly(2026, 9, 1),
                EndDate = new DateOnly(2026, 12, 31),
                MaxCapacity = 30,
                Status = OfferingStatus.OpenForEnrollment,
            }
        );
        var athleteA = NewAthlete(athleteAId, TenantA, BranchA);
        athleteA.FirstNameEn = "Tariq";
        athleteA.LastNameEn = "Al-Harbi";
        var athleteB = NewAthlete(athleteBId, TenantA, BranchB);
        athleteB.FirstNameEn = "Omar";
        athleteB.LastNameEn = "BranchB";
        db.Athletes.AddRange(athleteA, athleteB);

        db.Enrollments.AddRange(
            new AcademyEnrollment
            {
                Id = enrollmentAId,
                TenantId = TenantA,
                AthleteId = athleteAId,
                OfferingId = offeringAId,
                EnrollmentDate = new DateOnly(2026, 9, 5),
                Status = EnrollmentStatus.Active,
                PriceAmount = 1500m,
                PriceCurrency = "SAR",
                BillingStatus = BillingStatus.Unbilled,
            },
            new AcademyEnrollment
            {
                Id = enrollmentBId,
                TenantId = TenantA,
                AthleteId = athleteBId,
                OfferingId = offeringBId,
                EnrollmentDate = new DateOnly(2026, 9, 5),
                Status = EnrollmentStatus.Active,
                PriceAmount = 1800m,
                PriceCurrency = "SAR",
                BillingStatus = BillingStatus.Unbilled,
            }
        );
        await db.SaveChangesAsync();

        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .GetAccessibleBranchIdsAsync(
                TenantA,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(new[] { BranchA });

        var realGuard = new AcademyAssignmentScopeGuard(
            db,
            financeUser,
            Substitute.For<IPersonnelDirectoryReader>()
        );
        var enrollmentRepo = new AcademyRepository<AcademyEnrollment>(db);
        var athleteRepo = new AcademyRepository<AcademyAthlete>(db);
        var offeringRepo = new AcademyRepository<ProgramOffering>(db);
        var programRepo = new AcademyRepository<AcademyProgram>(db);

        var enrollmentsHandler = new GetEnrollmentsQueryHandler(
            enrollmentRepo,
            athleteRepo,
            offeringRepo,
            financeUser,
            scopeResolver,
            realGuard
        );
        var enrollmentsResult = await enrollmentsHandler.Handle(
            new GetEnrollmentsQuery(),
            CancellationToken.None
        );
        enrollmentsResult.IsSuccess.Should().BeTrue();
        enrollmentsResult.Value.Should().ContainSingle(e => e.Id == enrollmentAId);

        var financeContract = Substitute.For<IFinanceContract>();
        financeContract
            .GetReceivablesBySourceReferencesAsync(
                TenantA,
                Arg.Any<IReadOnlyList<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success<IReadOnlyList<FinanceReceivableDetailsDto>>(
                    Array.Empty<FinanceReceivableDetailsDto>()
                )
            );

        var feesHandler = new GetAcademyFeesReceivablesQueryHandler(
            enrollmentRepo,
            offeringRepo,
            programRepo,
            athleteRepo,
            financeContract,
            financeUser,
            scopeResolver,
            realGuard
        );
        var feesResult = await feesHandler.Handle(
            new GetAcademyFeesReceivablesQuery(),
            CancellationToken.None
        );
        feesResult.IsSuccess.Should().BeTrue();
        feesResult.Value.TotalCount.Should().Be(1);
        feesResult
            .Value.Items.Should()
            .ContainSingle(i => i.EnrollmentId == enrollmentAId && i.BranchId == BranchA);

        var mediator = Substitute.For<ISender>();
        mediator
            .Send(Arg.Any<GetAcademyFeesReceivablesQuery>(), Arg.Any<CancellationToken>())
            .Returns(call =>
                feesHandler.Handle(
                    call.Arg<GetAcademyFeesReceivablesQuery>(),
                    CancellationToken.None
                )
            );
        var sportsContract = Substitute.For<ISportsCoreContract>();
        sportsContract
            .GetActiveSportsAsync(Arg.Any<CancellationToken>())
            .Returns(
                Result.Success<IReadOnlyList<SportDto>>(
                    new[]
                    {
                        new SportDto(
                            FootballSportId,
                            "FOOTBALL",
                            "Football",
                            "كرة القدم",
                            null,
                            null,
                            true
                        ),
                    }
                )
            );

        var metricsHandler = new GetAcademyOperationalMetricsQueryHandler(
            enrollmentRepo,
            offeringRepo,
            programRepo,
            new AcademyRepository<AcademySeason>(db),
            new AcademyRepository<TrainingGroup>(db),
            new AcademyRepository<GroupMembership>(db),
            new AcademyRepository<AcademyTrial>(db),
            athleteRepo,
            mediator,
            financeUser,
            sportsContract,
            scopeResolver,
            realGuard,
            new AcademyRepository<TrainingSession>(db),
            new AcademyRepository<SessionAttendance>(db)
        );
        var metricsResult = await metricsHandler.Handle(
            new GetAcademyOperationalMetricsQuery(),
            CancellationToken.None
        );
        metricsResult.IsSuccess.Should().BeTrue();
        metricsResult.Value.TotalEnrollmentsCount.Should().Be(1);
        metricsResult
            .Value.EnrollmentsByBranch.Should()
            .ContainSingle(b => b.BranchId == BranchA && b.EnrollmentCount == 1);

        var restrictedResolver = Substitute.For<IRestrictedFieldsResolver>();
        restrictedResolver
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));
        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption
            .Encrypt(Arg.Any<Guid>())
            .Returns(call => $"enc-{call.Arg<Guid>():N}".Substring(0, 12));

        var financePlusAthletesUser = CreateBackofficeUser(
            TenantA,
            Guid.NewGuid(),
            new Dictionary<string, string>(),
            financePermissions.Concat(new[] { "academy-athletes.view" }).ToArray()
        );
        var financeAthletesGuard = new AcademyAssignmentScopeGuard(
            db,
            financePlusAthletesUser,
            Substitute.For<IPersonnelDirectoryReader>()
        );

        var exportProvider = new AcademyOperationalReportDatasetProvider(
            enrollmentRepo,
            offeringRepo,
            programRepo,
            athleteRepo,
            new AcademyRepository<TrainingGroup>(db),
            new AcademyRepository<GroupMembership>(db),
            new AcademyRepository<AcademyTrial>(db),
            financePlusAthletesUser,
            scopeResolver,
            financeAthletesGuard,
            restrictedResolver,
            idEncryption
        );

        var enrollmentsExport = await exportProvider.BuildAsync(
            "enrollments",
            null,
            null,
            null,
            "en",
            Core.Application.Documents.DocumentFormat.Csv,
            CancellationToken.None
        );
        enrollmentsExport.IsSuccess.Should().BeTrue();
        enrollmentsExport.Value.Sections!.Single().Rows.Count.Should().Be(1);
        enrollmentsExport
            .Value.Sections!.Single()
            .Rows[0]["EnrollmentId"]
            .Should()
            .Be(idEncryption.Encrypt(enrollmentAId));

        var athletesExport = await exportProvider.BuildAsync(
            "athletes",
            null,
            null,
            null,
            "en",
            Core.Application.Documents.DocumentFormat.Csv,
            CancellationToken.None
        );
        athletesExport.IsSuccess.Should().BeTrue();
        athletesExport
            .Value.Sections!.Single()
            .Rows.Count.Should()
            .Be(
                0,
                "Non-enrollments dataset export must continue requiring academy-sessions.view-all to avoid coach assignment restriction"
            );
    }

    [Fact]
    public async Task TenantAdmin_WithOmittedPermissionScopesAndNoCoachAssignments_RetrievesScopedTrainingGroups()
    {
        var tenantAdminPermissions = AcademyRoleTemplateCatalog.RolePermissions[
            AcademyRoleTemplateCatalog.TenantAdmin
        ];
        var tenantAdmin = CreateBackofficeUser(
            TenantA,
            Guid.NewGuid(),
            new Dictionary<string, string>(),
            tenantAdminPermissions.ToArray()
        );

        await using var db = CreateInMemoryDb(tenantAdmin);
        var seasonId = Guid.NewGuid();
        var programId = Guid.NewGuid();
        var offeringAId = Guid.NewGuid();
        var offeringBId = Guid.NewGuid();
        var groupAId = Guid.NewGuid();
        var groupBId = Guid.NewGuid();

        db.Seasons.Add(
            new AcademySeason
            {
                Id = seasonId,
                TenantId = TenantA,
                NameEn = "Autumn",
                NameAr = "خريف",
                StartDate = new DateOnly(2026, 9, 1),
                EndDate = new DateOnly(2026, 12, 31),
                Status = SeasonStatus.Active,
            }
        );
        db.Programs.Add(
            new AcademyProgram
            {
                Id = programId,
                TenantId = TenantA,
                SportId = FootballSportId,
                Code = "FB-01",
                NameEn = "Youth Football",
                NameAr = "كرة قدم",
                MinAge = 8,
                MaxAge = 14,
                Status = ProgramStatus.Published,
            }
        );
        db.Offerings.AddRange(
            new ProgramOffering
            {
                Id = offeringAId,
                TenantId = TenantA,
                ProgramId = programId,
                BranchId = BranchA,
                SeasonId = seasonId,
                NameEn = "Riyadh Offering",
                NameAr = "عرض الرياض",
                StartDate = new DateOnly(2026, 9, 1),
                EndDate = new DateOnly(2026, 12, 31),
                MaxCapacity = 25,
                Status = OfferingStatus.OpenForEnrollment,
            },
            new ProgramOffering
            {
                Id = offeringBId,
                TenantId = TenantA,
                ProgramId = programId,
                BranchId = BranchB,
                SeasonId = seasonId,
                NameEn = "Jeddah Offering",
                NameAr = "عرض جدة",
                StartDate = new DateOnly(2026, 9, 1),
                EndDate = new DateOnly(2026, 12, 31),
                MaxCapacity = 25,
                Status = OfferingStatus.OpenForEnrollment,
            }
        );
        db.TrainingGroups.AddRange(
            new TrainingGroup
            {
                Id = groupAId,
                TenantId = TenantA,
                OfferingId = offeringAId,
                NameEn = "Riyadh Eagles",
                NameAr = "صقور الرياض",
                MaxCapacity = 20,
                Status = TrainingGroupStatus.Active,
            },
            new TrainingGroup
            {
                Id = groupBId,
                TenantId = TenantA,
                OfferingId = offeringBId,
                NameEn = "Jeddah Falcons",
                NameAr = "صقور جدة",
                MaxCapacity = 20,
                Status = TrainingGroupStatus.Active,
            }
        );
        await db.SaveChangesAsync();

        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .GetAccessibleBranchIdsAsync(
                TenantA,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(new[] { BranchA });

        var handler = new GetTrainingGroupsQueryHandler(
            new AcademyRepository<TrainingGroup>(db),
            new AcademyRepository<ProgramOffering>(db),
            new AcademyRepository<TrainingGroupCoach>(db),
            Substitute.For<IPersonnelDirectoryReader>(),
            tenantAdmin,
            new AcademyRepository<AcademyProgram>(db),
            new AcademyRepository<AcademySeason>(db),
            scopeResolver,
            new AcademyAssignmentScopeGuard(
                db,
                tenantAdmin,
                Substitute.For<IPersonnelDirectoryReader>()
            )
        );

        var result = await handler.Handle(new GetTrainingGroupsQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().ContainSingle(g => g.Id == groupAId && g.BranchId == BranchA);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SessionAttendanceService_WithOmittedOrNullPermissionScopes_AllowsAuthorizedBranchAdminAndDeniesForeignBranch(
        bool useNullScopes
    )
    {
        var user = CreateBackofficeUser(
            TenantA,
            null,
            new Dictionary<string, string>(),
            AttendanceAccessPolicy.View,
            AttendanceAccessPolicy.Record,
            AttendanceAccessPolicy.Override,
            SessionAccessPolicy.ViewAll
        );
        if (useNullScopes)
        {
            user.PermissionScopes.Returns((IReadOnlyDictionary<string, string>)null!);
        }

        await using var db = CreateInMemoryDb(user);
        var athleteId = Guid.NewGuid();
        var sessionA = NewSession(Guid.NewGuid(), TenantA, BranchA, DateTime.UtcNow.AddHours(2));
        sessionA.AdvanceRowVersion();
        var sessionB = NewSession(Guid.NewGuid(), TenantA, BranchB, DateTime.UtcNow.AddHours(4));
        sessionB.AdvanceRowVersion();
        db.TrainingSessions.AddRange(sessionA, sessionB);
        await db.SaveChangesAsync();

        var service = CreateSessionAttendanceHarness(
            user,
            db,
            athleteId,
            staffReturns: null,
            allowedBranch: BranchA,
            deniedBranch: BranchB
        );

        var branchAGet = await service.GetAsync(sessionA.Id, CancellationToken.None);
        branchAGet.IsSuccess.Should().BeTrue();
        branchAGet.Value.CanRecord.Should().BeTrue();
        branchAGet.Value.CanCorrect.Should().BeTrue();

        var branchARecord = await service.RecordAsync(
            sessionA.Id,
            new BulkAttendanceRequest(
                Convert.ToBase64String(sessionA.RowVersion!),
                new[] { new AttendanceEntry(athleteId, nameof(AttendanceStatus.Present), null) }
            ),
            CancellationToken.None
        );
        branchARecord.IsSuccess.Should().BeTrue();
        branchARecord
            .Value.Records.Should()
            .ContainSingle(r =>
                r.AthleteId == athleteId && r.Status == nameof(AttendanceStatus.Present)
            );

        var branchBGet = await service.GetAsync(sessionB.Id, CancellationToken.None);
        branchBGet.IsFailure.Should().BeTrue();
        branchBGet.Error.Type.Should().Be(ErrorType.NotFound);

        var branchBRecord = await service.RecordAsync(
            sessionB.Id,
            new BulkAttendanceRequest(
                Convert.ToBase64String(sessionB.RowVersion!),
                new[] { new AttendanceEntry(athleteId, nameof(AttendanceStatus.Present), null) }
            ),
            CancellationToken.None
        );
        branchBRecord.IsFailure.Should().BeTrue();
        branchBRecord.Error.Type.Should().Be(ErrorType.NotFound);
    }

    [Fact]
    public async Task SessionAttendanceService_CoachWithoutViewAll_AccessesAssignedSessionAndIsDeniedUnassignedSessionInSameBranch()
    {
        var coachUserId = Guid.NewGuid();
        var coachStaffId = Guid.NewGuid();
        var user = CreateBackofficeUser(
            TenantA,
            coachUserId,
            new Dictionary<string, string>(),
            AttendanceAccessPolicy.View,
            AttendanceAccessPolicy.Record
        );

        await using var db = CreateInMemoryDb(user);
        var athleteId = Guid.NewGuid();
        var assignedSession = NewSession(
            Guid.NewGuid(),
            TenantA,
            BranchA,
            DateTime.UtcNow.AddHours(2)
        );
        assignedSession.AdvanceRowVersion();
        var unassignedSession = NewSession(
            Guid.NewGuid(),
            TenantA,
            BranchA,
            DateTime.UtcNow.AddHours(5)
        );
        unassignedSession.AdvanceRowVersion();
        db.TrainingSessions.AddRange(assignedSession, unassignedSession);
        db.SessionCoaches.Add(
            new TrainingSessionCoach
            {
                Id = Guid.NewGuid(),
                TenantId = TenantA,
                SessionId = assignedSession.Id,
                StaffMemberId = coachStaffId,
                FullName = "Coach Assigned",
            }
        );
        await db.SaveChangesAsync();

        var service = CreateSessionAttendanceHarness(
            user,
            db,
            athleteId,
            staffReturns: coachStaffId,
            allowedBranch: BranchA,
            deniedBranch: null
        );

        var assignedGet = await service.GetAsync(assignedSession.Id, CancellationToken.None);
        assignedGet.IsSuccess.Should().BeTrue();
        assignedGet.Value.CanRecord.Should().BeTrue();
        assignedGet.Value.CanCorrect.Should().BeFalse();

        var assignedRecord = await service.RecordAsync(
            assignedSession.Id,
            new BulkAttendanceRequest(
                Convert.ToBase64String(assignedSession.RowVersion!),
                new[] { new AttendanceEntry(athleteId, nameof(AttendanceStatus.Present), null) }
            ),
            CancellationToken.None
        );
        assignedRecord.IsSuccess.Should().BeTrue();

        var unassignedGet = await service.GetAsync(unassignedSession.Id, CancellationToken.None);
        unassignedGet.IsFailure.Should().BeTrue();
        unassignedGet.Error.Type.Should().Be(ErrorType.NotFound);

        var unassignedRecord = await service.RecordAsync(
            unassignedSession.Id,
            new BulkAttendanceRequest(
                Convert.ToBase64String(unassignedSession.RowVersion!),
                new[] { new AttendanceEntry(athleteId, nameof(AttendanceStatus.Present), null) }
            ),
            CancellationToken.None
        );
        unassignedRecord.IsFailure.Should().BeTrue();
        unassignedRecord.Error.Type.Should().Be(ErrorType.NotFound);
    }

    [Fact]
    public async Task SessionAttendanceService_AuditorWithViewOnlyAndOmittedScopes_GetsReadOnlyRegisterAndCannotRecord()
    {
        var user = CreateBackofficeUser(
            TenantA,
            null,
            new Dictionary<string, string>(),
            AttendanceAccessPolicy.View,
            SessionAccessPolicy.ViewAll
        );

        await using var db = CreateInMemoryDb(user);
        var athleteId = Guid.NewGuid();
        var sessionA = NewSession(Guid.NewGuid(), TenantA, BranchA, DateTime.UtcNow.AddHours(3));
        sessionA.AdvanceRowVersion();
        db.TrainingSessions.Add(sessionA);
        await db.SaveChangesAsync();

        var service = CreateSessionAttendanceHarness(
            user,
            db,
            athleteId,
            staffReturns: null,
            allowedBranch: BranchA,
            deniedBranch: null
        );

        var register = await service.GetAsync(sessionA.Id, CancellationToken.None);
        register.IsSuccess.Should().BeTrue();
        register.Value.CanRecord.Should().BeFalse();
        // CanCorrect mirrors AttendanceAccessPolicy.Override permission evaluation on AttendanceRegister.
        register.Value.CanCorrect.Should().BeFalse();

        var deniedRecord = await service.RecordAsync(
            sessionA.Id,
            new BulkAttendanceRequest(
                Convert.ToBase64String(sessionA.RowVersion!),
                new[] { new AttendanceEntry(athleteId, nameof(AttendanceStatus.Present), null) }
            ),
            CancellationToken.None
        );
        deniedRecord.IsFailure.Should().BeTrue();
        deniedRecord.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    private static SessionAttendanceService CreateSessionAttendanceHarness(
        ICurrentUser user,
        PostgreSqlAcademyDbContext db,
        Guid athleteId,
        Guid? staffReturns,
        Guid allowedBranch,
        Guid? deniedBranch
    )
    {
        var staff = Substitute.For<IPersonnelDirectoryReader>();
        if (user.Id.HasValue)
        {
            staff
                .GetActivePersonnelIdForUserAsync(
                    TenantA,
                    user.Id.Value,
                    Arg.Any<CancellationToken>()
                )
                .Returns(staffReturns);
        }

        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .CanAccessBranchAsync(
                TenantA,
                allowedBranch,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        if (deniedBranch.HasValue)
        {
            scopeResolver
                .CanAccessBranchAsync(
                    TenantA,
                    deniedBranch.Value,
                    "branches.scope-override",
                    Arg.Any<CancellationToken>()
                )
                .Returns(false);
        }

        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(new DateTime(2026, 11, 30, 10, 0, 0, DateTimeKind.Utc));

        var attendanceStore = Substitute.For<ISessionAttendanceStore>();
        attendanceStore
            .RegisterAsync(Arg.Any<TrainingSession>(), Arg.Any<CancellationToken>())
            .Returns(
                new[] { new AttendanceRow(athleteId, "Youssef Mansour", "يوسف منصور", true, null) }
            );
        attendanceStore
            .CanRecordAllAsync(
                Arg.Any<TrainingSession>(),
                Arg.Any<Guid[]>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        attendanceStore
            .SaveBulkAsync(
                Arg.Any<TrainingSession>(),
                Arg.Any<IReadOnlyList<SessionAttendance>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        return new SessionAttendanceService(
            user,
            staff,
            clock,
            new TrainingSessionStore(db),
            attendanceStore,
            Substitute.For<IStringLocalizer<SessionAttendanceService>>(),
            scopeResolver
        );
    }

    private static ICurrentUser CreatePlatformAdminUser(Guid tenantId)
    {
        var user = Substitute.For<ICurrentUser>();
        user.Id.Returns(Guid.NewGuid());
        user.TenantId.Returns(tenantId);
        user.IsAdmin.Returns(true);
        user.IsAuthenticated.Returns(true);
        user.IsSystemProtectedAdmin.Returns(true);
        user.CanAccessTenant(tenantId).Returns(true);
        return user;
    }

    private static TrainingSession NewSession(
        Guid id,
        Guid tenantId,
        Guid branchId,
        DateTime startUtc
    ) =>
        new()
        {
            Id = id,
            TenantId = tenantId,
            GroupId = Guid.NewGuid(),
            OfferingId = Guid.NewGuid(),
            BranchId = branchId,
            GroupNameEn = "Squad A",
            GroupNameAr = "فرقة أ",
            OfferingNameEn = "Offering",
            OfferingNameAr = "برنامج",
            StartUtc = startUtc,
            EndUtc = startUtc.AddHours(1),
            TimeZoneId = "Asia/Riyadh",
            OccurrenceDate = DateOnly.FromDateTime(startUtc),
        };

    private static AcademyAthlete NewAthlete(
        Guid id,
        Guid tenantId,
        Guid? primaryBranchId,
        string? qrToken = null
    ) =>
        new()
        {
            Id = id,
            TenantId = tenantId,
            PartyId = Guid.NewGuid(),
            AthleteProfileId = Guid.NewGuid(),
            PrimaryBranchId = primaryBranchId,
            MembershipNumber = $"ATH-{id.ToString("N")[..5]}",
            QrCodeToken = qrToken,
            FirstNameEn = "Youssef",
            LastNameEn = "Mansour",
            FirstNameAr = "يوسف",
            LastNameAr = "منصور",
            DateOfBirth = new DateOnly(2013, 5, 1),
            Gender = "Male",
            IsMinor = true,
            MedicalClearanceSigned = true,
            GuardianConsentSigned = true,
            IntakeDate = new DateOnly(2026, 9, 1),
            Status = "Active",
        };
}
