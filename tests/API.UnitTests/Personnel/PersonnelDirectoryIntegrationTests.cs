using Academy.Application.Abstractions;
using Academy.Application.Commands;
using Academy.Application.DTOs;
using Academy.Application.Queries;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using Academy.Infrastructure.Persistence;
using Academy.Infrastructure.Security;
using Academy.Infrastructure.Services;
using AstraFlow.Assertions;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Infrastructure.Persistence;
using Contacts.Infrastructure.Persistence.Repositories;
using Contacts.Infrastructure.Services;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Personnel;
using Core.Application.Abstractions.Sports;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Services;
using Core.Infrastructure.Database;
using Hrms.Domain.Entities;
using Hrms.Infrastructure.Persistence;
using Hrms.Infrastructure.Persistence.Repositories;
using Hrms.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace API.UnitTests.Personnel;

/// <summary>
/// Verifies <see cref="HrmsPersonnelDirectoryReader"/> (primary),
/// <see cref="ContactsPersonnelDirectoryReader"/> (fallback with fail-closed branch check),
/// <see cref="CompositePersonnelDirectoryReader"/> switching behavior, and Academy coach/scope
/// consumers working identically with and without HRMS enabled.
/// </summary>
public sealed class PersonnelDirectoryIntegrationTests
{
    private static IUserReader CreateUserReader(Guid tenantId, params Guid[] verifiedIds)
    {
        var users = Substitute.For<IUserReader>();
        users
            .GetUnambiguousOperationalUserIdsAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(call =>
                (IReadOnlySet<Guid>)
                    call.ArgAt<IReadOnlyCollection<Guid>>(1)
                        .Where(id => verifiedIds.Contains(id))
                        .ToHashSet()
            );
        return users;
    }

    [Fact]
    public async Task HrmsPersonnelDirectory_OnlyRoutesUniqueActiveOperationalLinks()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var unknown = Guid.NewGuid();
        var duplicate = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        await using var db = CreateHrmsDb(CreateTenantUser(tenantId, userId));
        StaffMember Member(Guid link, bool active = true) =>
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                FirstName = "Local",
                LastName = "Coach",
                IdentityUserId = link,
                HomeBranchId = branchId,
                IsActive = active,
            };
        var allowed = Member(userId);
        var denied = Member(unknown);
        var repeated = Member(duplicate);
        var inactive = Member(userId, false);
        db.StaffMembers.AddRange(allowed, denied, repeated, Member(duplicate), inactive);
        await db.SaveChangesAsync();
        var users = CreateUserReader(tenantId, userId, duplicate);
        var staff = new StaffMemberRepository(db);
        var directory = new HrmsPersonnelDirectoryReader(
            new StaffReader(staff, users),
            staff,
            users
        );

        var single = await directory.GetByIdAsync(tenantId, denied.Id);
        single.IsSuccess.Should().BeTrue();
        single.Value.IdentityUserId.Should().BeNull();
        (await directory.GetByIdAsync(tenantId, repeated.Id))
            .Value.IdentityUserId.Should()
            .BeNull();
        (await directory.GetByIdAsync(tenantId, inactive.Id))
            .Value.IdentityUserId.Should()
            .BeNull();
        (await directory.GetByIdAsync(tenantId, allowed.Id))
            .Value.IdentityUserId.Should()
            .Be(userId);
        (await directory.GetActivePersonnelIdForUserAsync(tenantId, unknown)).Should().BeNull();
        (await directory.GetAssignedOrganizationUnitIdsForUserAsync(tenantId, unknown))
            .Should()
            .BeEmpty();

        users.ClearReceivedCalls();
        var batch = await directory.GetByIdsAsync(
            tenantId,
            [allowed.Id, denied.Id, repeated.Id, inactive.Id]
        );
        batch[allowed.Id].IdentityUserId.Should().Be(userId);
        batch[denied.Id].IdentityUserId.Should().BeNull();
        batch[repeated.Id].IdentityUserId.Should().BeNull();
        batch[inactive.Id].IdentityUserId.Should().BeNull();
        await users
            .Received(1)
            .GetUnambiguousOperationalUserIdsAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            );

        users.ClearReceivedCalls();
        var results = await directory.SearchActiveAsync(tenantId, branchId: branchId);
        results.Count.Should().Be(4);
        results.Single(r => r.IdentityUserId.HasValue).IdentityUserId.Should().Be(userId);
        await users
            .Received(1)
            .GetUnambiguousOperationalUserIdsAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task HrmsPersonnelDirectoryReader_QueriesStaffMembersAndBranchAssignmentsWithTenantIsolation()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var branchA = Guid.NewGuid();
        var branchB = Guid.NewGuid();
        var userId = Guid.NewGuid();

        var user = CreateTenantUser(tenantA, userId);
        await using var db = CreateHrmsDb(user);

        var coach = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = tenantA,
            IdentityUserId = userId,
            FirstName = "Karim",
            LastName = "Hassan",
            Email = "karim@scripe.test",
            HomeBranchId = branchA,
            IsActive = true,
        };
        var inactive = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = tenantA,
            FirstName = "Inactive",
            LastName = "Staff",
            HomeBranchId = branchA,
            IsActive = false,
        };
        var foreign = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = tenantB,
            IdentityUserId = userId,
            FirstName = "Foreign",
            LastName = "Coach",
            HomeBranchId = branchA,
            IsActive = true,
        };
        db.StaffMembers.AddRange(coach, inactive, foreign);
        db.StaffAssignments.Add(
            new StaffAssignment
            {
                Id = Guid.NewGuid(),
                TenantId = tenantA,
                StaffMemberId = coach.Id.ToString("D"),
                OrganizationUnitId = branchB.ToString("D"),
                AssignmentType = "Branch",
                ValidFrom = DateTime.UtcNow.AddDays(-5),
            }
        );
        await db.SaveChangesAsync();

        var staffRepo = new StaffMemberRepository(db);
        var assignmentRepo = new StaffAssignmentRepository(db);
        var users = CreateUserReader(tenantA, userId);
        var staffReader = new StaffReader(staffRepo, users, assignmentRepo);
        var source = new HrmsPersonnelDirectoryReader(
            staffReader,
            staffRepo,
            users,
            assignmentRepo
        );

        var currentBranches = await source.GetActiveBranchIdsByPersonnelAsync(
            tenantA,
            [coach.Id, inactive.Id, foreign.Id]
        );
        currentBranches.Count.Should().Be(1);
        currentBranches[coach.Id].Contains(branchA).Should().BeTrue();
        currentBranches[coach.Id].Contains(branchB).Should().BeTrue();
        source.Source.Should().Be(PersonnelSource.Hrms);
        source.RequiredFeatureFlag.Should().Be("Hrms.Enabled");

        var single = await source.GetByIdAsync(tenantA, coach.Id);
        single.IsSuccess.Should().BeTrue();
        single.Value.Source.Should().Be(PersonnelSource.Hrms);
        single.Value.FullName.Should().Be("Karim Hassan");
        single.Value.Email.Should().Be("karim@scripe.test");
        single.Value.PrimaryBranchId.Should().Be(branchA);

        var crossTenant = await source.GetByIdAsync(tenantA, foreign.Id);
        crossTenant.IsFailure.Should().BeTrue();

        var batch = await source.GetByIdsAsync(tenantA, [coach.Id, foreign.Id, Guid.NewGuid()]);
        batch.Should().ContainKey(coach.Id);
        batch.Should().NotContainKey(foreign.Id);

        (await source.GetActivePersonnelIdForUserAsync(tenantA, userId)).Should().Be(coach.Id);
        (await source.GetAssignedOrganizationUnitIdsForUserAsync(tenantA, userId))
            .Should()
            .BeEquivalentTo([branchA, branchB]);

        var byHomeBranch = await source.SearchActiveAsync(tenantA, "Karim", branchA);
        byHomeBranch.Should().ContainSingle(x => x.PersonnelId == coach.Id);

        var byAssignedBranch = await source.SearchActiveAsync(tenantA, null, branchB);
        byAssignedBranch.Should().ContainSingle(x => x.PersonnelId == coach.Id);

        var byForeignBranch = await source.SearchActiveAsync(tenantA, null, Guid.NewGuid());
        byForeignBranch.Should().BeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ContactsPersonnelDirectory_RejectsKeysSharedByDifferentPeople(bool reverse)
    {
        var tenantId = Guid.NewGuid();
        var actorA = Guid.NewGuid();
        var actorB = Guid.NewGuid();
        var shared = Guid.NewGuid();
        var profileA = Guid.NewGuid();
        var contactB = Guid.NewGuid();
        var sameRow = Guid.NewGuid();
        await using var db = CreateContactDb(CreateTenantUser(tenantId, actorA));

        void AddPerson(Guid contactId, Guid profileId, Guid userId, string name)
        {
            db.Contacts.Add(
                new Contact
                {
                    Id = contactId,
                    TenantId = tenantId,
                    Type = ContactType.Person,
                    DisplayName = name,
                    IsActive = true,
                    LinkedUserId = userId,
                }
            );
            db.PersonProfiles.Add(
                new PersonProfile
                {
                    Id = profileId,
                    TenantId = tenantId,
                    ContactId = contactId,
                    FirstName = name,
                    LastName = "Coach",
                    FullName = $"{name} Coach",
                }
            );
        }

        if (reverse)
            AddPerson(contactB, shared, actorB, "Hana");
        AddPerson(shared, profileA, actorA, "Omar");
        if (!reverse)
            AddPerson(contactB, shared, actorB, "Hana");
        AddPerson(sameRow, sameRow, Guid.NewGuid(), "Mona");
        await db.SaveChangesAsync();

        var reader = new ContactsPersonnelDirectoryReader(
            new PersonProfileRepository(db),
            new ContactPointRepository(db)
        );
        var single = await reader.GetByIdAsync(tenantId, shared);
        var batch = await reader.GetByIdsAsync(
            tenantId,
            [shared, profileA, contactB, shared, sameRow]
        );

        single.IsFailure.Should().BeTrue();
        batch.Should().NotContainKey(shared);
        batch[profileA].IdentityUserId.Should().Be(actorA);
        batch[contactB].IdentityUserId.Should().Be(actorB);
        batch[sameRow].PersonnelId.Should().Be(sameRow);
        (await reader.GetByIdAsync(tenantId, sameRow)).IsSuccess.Should().BeTrue();
        (await reader.GetActivePersonnelIdForUserAsync(tenantId, actorA)).Should().Be(profileA);
        (await reader.GetActivePersonnelIdForUserAsync(tenantId, actorB)).Should().BeNull();
        (await reader.SearchActiveAsync(tenantId, "Hana")).Should().BeEmpty();
        (await reader.SearchActiveAsync(tenantId, "Mona")).Should().ContainSingle();
    }

    [Fact]
    public async Task ContactsPersonnelDirectoryReader_ResolvesPeopleAndFailsClosedOnMissingOrInvalidBranch()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var validBranchId = Guid.NewGuid();
        var inactiveBranchId = Guid.NewGuid();
        var foreignBranchId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        var user = CreateTenantUser(tenantA, userId);
        await using var db = CreateContactDb(user);

        var contactAId = Guid.NewGuid();
        var personAId = Guid.NewGuid();
        var foreignContactId = Guid.NewGuid();
        var foreignPersonId = Guid.NewGuid();

        db.Contacts.AddRange(
            new Contact
            {
                Id = contactAId,
                TenantId = tenantA,
                Type = ContactType.Person,
                DisplayName = "Nadia Mansour",
                IsActive = true,
                LinkedUserId = userId,
            },
            new Contact
            {
                Id = foreignContactId,
                TenantId = tenantB,
                Type = ContactType.Person,
                DisplayName = "Foreign Person",
                IsActive = true,
                LinkedUserId = userId,
            }
        );
        db.PersonProfiles.AddRange(
            new PersonProfile
            {
                Id = personAId,
                TenantId = tenantA,
                ContactId = contactAId,
                FirstName = "Nadia",
                LastName = "Mansour",
                FullName = "Nadia Mansour",
            },
            new PersonProfile
            {
                Id = foreignPersonId,
                TenantId = tenantB,
                ContactId = foreignContactId,
                FirstName = "Foreign",
                LastName = "Person",
                FullName = "Foreign Person",
            }
        );
        db.ContactPoints.Add(
            new ContactPoint
            {
                Id = Guid.NewGuid(),
                TenantId = tenantA,
                ContactId = contactAId,
                Type = ContactPointType.Email,
                Value = "nadia@contact.test",
                IsPrimary = true,
            }
        );
        await db.SaveChangesAsync();

        var branchReader = Substitute.For<IBranchReader>();
        branchReader
            .GetByIdAsync(tenantA, validBranchId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(new BranchSummary(validBranchId, tenantA, "Maadi", "MAD", true))
            );
        branchReader
            .GetByIdAsync(tenantA, inactiveBranchId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new BranchSummary(inactiveBranchId, tenantA, "Closed", "CLS", IsActive: false)
                )
            );
        branchReader
            .GetByIdAsync(tenantA, foreignBranchId, Arg.Any<CancellationToken>())
            .Returns(Result.Failure<BranchSummary>(Error.NotFound("Branch not found.")));

        var personRepo = new PersonProfileRepository(db);
        var contactRepo = new ContactPointRepository(db);
        var withBranchReader = new ContactsPersonnelDirectoryReader(
            personRepo,
            contactRepo,
            branchReader
        );
        var withoutBranchReader = new ContactsPersonnelDirectoryReader(
            personRepo,
            contactRepo,
            branchReader: null
        );

        withBranchReader.Source.Should().Be(PersonnelSource.Contacts);
        withBranchReader.RequiredFeatureFlag.Should().BeNull();

        var byPerson = await withBranchReader.GetByIdAsync(tenantA, personAId);
        byPerson.IsSuccess.Should().BeTrue();
        byPerson.Value.Source.Should().Be(PersonnelSource.Contacts);
        byPerson.Value.Email.Should().Be("nadia@contact.test");
        byPerson.Value.ContactId.Should().Be(contactAId);

        var byContact = await withBranchReader.GetByIdAsync(tenantA, contactAId);
        byContact.IsSuccess.Should().BeTrue();
        byContact.Value.PersonnelId.Should().Be(personAId);

        var batch = await withBranchReader.GetByIdsAsync(tenantA, [personAId, foreignPersonId]);
        batch.Should().ContainKey(personAId);
        batch.Should().NotContainKey(foreignPersonId);

        (await withBranchReader.GetActivePersonnelIdForUserAsync(tenantA, userId))
            .Should()
            .Be(personAId);
        byPerson.Value.IdentityUserId.Should().Be(userId);
        // #25.1 zero-circularity invariant: Contacts never reads Identity assignments
        (await withBranchReader.GetAssignedOrganizationUnitIdsForUserAsync(tenantA, userId))
            .Should()
            .BeEmpty();

        (await withBranchReader.SearchActiveAsync(tenantA, "Nadia", branchId: null))
            .Should()
            .ContainSingle(p => p.PersonnelId == personAId);
        (await withBranchReader.SearchActiveAsync(tenantA, "Nadia", validBranchId))
            .Should()
            .ContainSingle(p => p.PersonnelId == personAId);

        // Fail closed when branch is inactive, foreign, Guid.Empty, or IBranchReader is null
        (await withBranchReader.SearchActiveAsync(tenantA, null, inactiveBranchId))
            .Should()
            .BeEmpty();
        (await withBranchReader.SearchActiveAsync(tenantA, null, foreignBranchId))
            .Should()
            .BeEmpty();
        (await withBranchReader.SearchActiveAsync(tenantA, null, Guid.Empty)).Should().BeEmpty();
        (await withoutBranchReader.SearchActiveAsync(tenantA, null, validBranchId))
            .Should()
            .BeEmpty();
    }

    [Fact]
    public async Task ContactsPersonnelDirectoryReader_NeverTreatsCustomerAccountAsOperationalUser()
    {
        var tenantId = Guid.NewGuid();
        var customerOnlyAccountId = Guid.NewGuid();
        var dualCustomerAccountId = Guid.NewGuid();
        var dualOperationalUserId = Guid.NewGuid();

        var user = CreateTenantUser(tenantId, dualOperationalUserId);
        await using var db = CreateContactDb(user);

        var customerOnlyContactId = Guid.NewGuid();
        var customerOnlyPersonId = Guid.NewGuid();
        var dualContactId = Guid.NewGuid();
        var dualPersonId = Guid.NewGuid();

        db.Contacts.AddRange(
            new Contact
            {
                Id = customerOnlyContactId,
                TenantId = tenantId,
                Type = ContactType.Person,
                DisplayName = "Customer Only",
                IsActive = true,
                LinkedCustomerAccountId = customerOnlyAccountId,
                LinkedUserId = null,
            },
            new Contact
            {
                Id = dualContactId,
                TenantId = tenantId,
                Type = ContactType.Person,
                DisplayName = "Dual Linked",
                IsActive = true,
                LinkedCustomerAccountId = dualCustomerAccountId,
                LinkedUserId = dualOperationalUserId,
            }
        );
        db.PersonProfiles.AddRange(
            new PersonProfile
            {
                Id = customerOnlyPersonId,
                TenantId = tenantId,
                ContactId = customerOnlyContactId,
                FirstName = "Customer",
                LastName = "Only",
                FullName = "Customer Only",
            },
            new PersonProfile
            {
                Id = dualPersonId,
                TenantId = tenantId,
                ContactId = dualContactId,
                FirstName = "Dual",
                LastName = "Linked",
                FullName = "Dual Linked",
            }
        );
        await db.SaveChangesAsync();

        var reader = new ContactsPersonnelDirectoryReader(
            new PersonProfileRepository(db),
            new ContactPointRepository(db),
            branchReader: null
        );

        // CustomerAccount-only Contact must never resolve as an operational User
        (await reader.GetActivePersonnelIdForUserAsync(tenantId, customerOnlyAccountId))
            .Should()
            .BeNull();
        var customerOnlySummary = await reader.GetByIdAsync(tenantId, customerOnlyPersonId);
        customerOnlySummary.IsSuccess.Should().BeTrue();
        customerOnlySummary.Value.IdentityUserId.Should().BeNull();

        // Dual-linked Contact resolves strictly by LinkedUserId, never LinkedCustomerAccountId
        (await reader.GetActivePersonnelIdForUserAsync(tenantId, dualCustomerAccountId))
            .Should()
            .BeNull();
        (await reader.GetActivePersonnelIdForUserAsync(tenantId, dualOperationalUserId))
            .Should()
            .Be(dualPersonId);
        var dualSummary = await reader.GetByIdAsync(tenantId, dualPersonId);
        dualSummary.IsSuccess.Should().BeTrue();
        dualSummary.Value.IdentityUserId.Should().Be(dualOperationalUserId);
    }

    [Theory]
    [InlineData(true, PersonnelSource.Hrms)]
    [InlineData(false, PersonnelSource.Contacts)]
    public async Task AcademyConsumers_WorkWithAndWithoutHrms_UsingCompositePersonnelDirectoryReader(
        bool hrmsEnabled,
        PersonnelSource expectedSource
    )
    {
        var tenantId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var programId = Guid.NewGuid();
        var sportId = Guid.NewGuid();
        var personnelId = Guid.NewGuid();
        var contactId = Guid.NewGuid();

        var hrmsUser = CreateTenantUser(
            tenantId,
            userId,
            ["academy-groups.update", "academy-groups.view"]
        );
        hrmsUser.IsOperationalUser.Returns(true);
        hrmsUser.HasRole("TenantUser").Returns(true);

        await using var hrmsDb = CreateHrmsDb(hrmsUser);
        hrmsDb.StaffMembers.Add(
            new StaffMember
            {
                Id = personnelId,
                TenantId = tenantId,
                IdentityUserId = userId,
                FirstName = "HRMS",
                LastName = "Coach",
                Email = "hrms.coach@scripe.test",
                HomeBranchId = branchId,
                IsActive = true,
            }
        );
        await hrmsDb.SaveChangesAsync();

        await using var contactDb = CreateContactDb(hrmsUser);
        contactDb.Contacts.Add(
            new Contact
            {
                Id = contactId,
                TenantId = tenantId,
                Type = ContactType.Person,
                DisplayName = "Contact Coach",
                IsActive = true,
                LinkedUserId = userId,
            }
        );
        contactDb.PersonProfiles.Add(
            new PersonProfile
            {
                Id = personnelId,
                TenantId = tenantId,
                ContactId = contactId,
                FirstName = "Contact",
                LastName = "Coach",
                FullName = "Contact Coach",
            }
        );
        contactDb.ContactPoints.Add(
            new ContactPoint
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                ContactId = contactId,
                Type = ContactPointType.Email,
                Value = "contact.coach@scripe.test",
                IsPrimary = true,
            }
        );
        await contactDb.SaveChangesAsync();

        var staffRepo = new StaffMemberRepository(hrmsDb);
        var assignmentRepo = new StaffAssignmentRepository(hrmsDb);
        var users = CreateUserReader(tenantId, userId);
        var hrmsSource = new HrmsPersonnelDirectoryReader(
            new StaffReader(staffRepo, users, assignmentRepo),
            staffRepo,
            users,
            assignmentRepo
        );
        var branchReader = Substitute.For<IBranchReader>();
        branchReader
            .GetByIdAsync(tenantId, branchId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(new BranchSummary(branchId, tenantId, "Main", "MN", true)));
        var contactSource = new ContactsPersonnelDirectoryReader(
            new PersonProfileRepository(contactDb),
            new ContactPointRepository(contactDb),
            branchReader
        );

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(tenantId, "Hrms.Enabled", Arg.Any<CancellationToken>())
            .Returns(hrmsEnabled);

        IPersonnelDirectoryReader composite = hrmsEnabled
            ? new CompositePersonnelDirectoryReader([hrmsSource, contactSource], featureChecker)
            : new CompositePersonnelDirectoryReader([contactSource], featureChecker);

        var academyDb = CreateAcademyDb(hrmsUser);
        var groupRepo = Substitute.For<IAcademyRepository<TrainingGroup>>();
        var coachRepo = Substitute.For<IAcademyRepository<TrainingGroupCoach>>();
        var offeringRepo = Substitute.For<IAcademyRepository<ProgramOffering>>();
        var programRepo = Substitute.For<IAcademyRepository<AcademyProgram>>();
        var unitOfWork = Substitute.For<IAcademyUnitOfWork>();

        groupRepo
            .GetByIdAsync(groupId, Arg.Any<CancellationToken>())
            .Returns(
                new TrainingGroup
                {
                    Id = groupId,
                    TenantId = tenantId,
                    OfferingId = offeringId,
                    Status = TrainingGroupStatus.Active,
                }
            );
        offeringRepo
            .GetByIdAsync(offeringId, Arg.Any<CancellationToken>())
            .Returns(
                new ProgramOffering
                {
                    Id = offeringId,
                    TenantId = tenantId,
                    BranchId = branchId,
                    ProgramId = programId,
                }
            );
        programRepo
            .GetByIdAsync(programId, Arg.Any<CancellationToken>())
            .Returns(
                new AcademyProgram
                {
                    Id = programId,
                    TenantId = tenantId,
                    SportId = sportId,
                    NameEn = "Football",
                }
            );
        coachRepo.GetAllAsync(Arg.Any<CancellationToken>()).Returns(new List<TrainingGroupCoach>());

        var sportsContract = Substitute.For<ISportsCoreContract>();
        sportsContract
            .IsCoachQualifiedForSportAsync(
                tenantId,
                personnelId,
                sportId,
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success(true));
        var coachProfile = new CoachSportProfileDto(
            Guid.NewGuid(),
            personnelId,
            tenantId,
            sportId,
            "Football",
            "كرة القدم",
            null,
            null,
            null,
            "AFC Pro",
            "LIC-PRO-1",
            DateOnly.FromDateTime(DateTime.UtcNow.AddYears(1)),
            true
        );
        sportsContract
            .GetCoachProfilesAsync(personnelId, tenantId, Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<CoachSportProfileDto>>([coachProfile]));
        sportsContract
            .GetActiveCoachesBySportAsync(tenantId, sportId, Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<CoachSportProfileDto>>([coachProfile]));

        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .CanAccessBranchAsync(
                tenantId,
                branchId,
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var assignHandler = new AssignGroupCoachCommandHandler(
            groupRepo,
            coachRepo,
            offeringRepo,
            programRepo,
            composite,
            sportsContract,
            unitOfWork,
            hrmsUser,
            scopeResolver
        );
        var assignResult = await assignHandler.Handle(
            new AssignGroupCoachCommand(groupId, personnelId, GroupCoachRole.HeadCoach),
            CancellationToken.None
        );
        assignResult.IsSuccess.Should().BeTrue();
        assignResult.Value.StaffFullName.Should().Be(hrmsEnabled ? "HRMS Coach" : "Contact Coach");

        var availableHandler = new GetAvailableCoachesQueryHandler(
            sportsContract,
            composite,
            hrmsUser,
            scopeResolver
        );
        var availableResult = await availableHandler.Handle(
            new GetAvailableCoachesQuery(sportId, branchId),
            CancellationToken.None
        );
        availableResult.IsSuccess.Should().BeTrue();
        availableResult.Value.Should().ContainSingle(c => c.StaffMemberId == personnelId);

        if (hrmsEnabled)
        {
            // The second coach has no operational login. Only a current branch assignment makes
            // this staff record eligible for selection in the requested group.
            var otherCoach = new StaffMember
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                FirstName = "Other",
                LastName = "Coach",
                HomeBranchId = Guid.NewGuid(),
                IsActive = true,
            };
            hrmsDb.StaffMembers.Add(otherCoach);
            await hrmsDb.SaveChangesAsync();
            var otherProfile = coachProfile with
            {
                Id = Guid.NewGuid(),
                StaffMemberId = otherCoach.Id,
            };
            sportsContract
                .GetActiveCoachesBySportAsync(tenantId, sportId, Arg.Any<CancellationToken>())
                .Returns(
                    Result.Success<IReadOnlyList<CoachSportProfileDto>>([
                        coachProfile,
                        otherProfile,
                    ])
                );
            var restricted = await availableHandler.Handle(
                new GetAvailableCoachesQuery(sportId, branchId),
                default
            );
            restricted.Value.Count.Should().Be(1);
            restricted.Value.Single().StaffMemberId.Should().Be(personnelId);
            var forbidden = await assignHandler.Handle(
                new AssignGroupCoachCommand(groupId, otherCoach.Id, GroupCoachRole.HeadCoach),
                default
            );
            forbidden.IsFailure.Should().BeTrue();
            forbidden.Error.Code.Should().Be("Error.NotFound");

            scopeResolver
                .GetAccessibleBranchIdsAsync(
                    tenantId,
                    Arg.Any<IReadOnlyCollection<Guid>>(),
                    Arg.Any<string?>(),
                    Arg.Any<CancellationToken>()
                )
                .Returns(new[] { branchId });
            var implicitScope = await availableHandler.Handle(
                new GetAvailableCoachesQuery(sportId),
                default
            );
            implicitScope.Value.Single().StaffMemberId.Should().Be(personnelId);

            hrmsDb.StaffAssignments.Add(
                new StaffAssignment
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    StaffMemberId = otherCoach.Id.ToString("D"),
                    OrganizationUnitId = branchId.ToString("D"),
                    AssignmentType = "Branch",
                    ValidFrom = DateTime.UtcNow.AddDays(-1),
                }
            );
            await hrmsDb.SaveChangesAsync();
            var included = await availableHandler.Handle(
                new GetAvailableCoachesQuery(sportId, branchId),
                default
            );
            included.Value.Count.Should().Be(2);
        }

        academyDb.GroupCoaches.Add(
            new TrainingGroupCoach
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                GroupId = groupId,
                StaffMemberId = personnelId,
                IsActive = true,
            }
        );
        await academyDb.SaveChangesAsync();

        var guard = new AcademyAssignmentScopeGuard(academyDb, hrmsUser, composite);
        (await guard.GetCurrentStaffMemberIdAsync(tenantId)).Should().Be(personnelId);
        (await guard.IsAssignedCoachForGroupAsync(tenantId, groupId)).Should().BeTrue();

        var resolvedSummary = await composite.GetByIdAsync(tenantId, personnelId);
        resolvedSummary.IsSuccess.Should().BeTrue();
        resolvedSummary.Value.Source.Should().Be(expectedSource);

        var notificationService = Substitute.For<INotificationService>();
        var userReader = Substitute.For<IUserReader>();
        userReader
            .GetUsersWithPermissionAsync(
                tenantId,
                Arg.Any<string>(),
                branchId,
                Arg.Any<CancellationToken>()
            )
            .Returns(Array.Empty<UserSummary>());
        var tenantResolver = Substitute.For<ITenantInfoResolver>();
        tenantResolver
            .GetByIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(new TenantBasicInfo(tenantId, "Club", "CLUB", IsActive: true));

        var sessionStart = DateTime.UtcNow.AddMinutes(10);
        var session = new TrainingSession
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            GroupId = groupId,
            OfferingId = offeringId,
            BranchId = branchId,
            GroupNameEn = "U12 Lions",
            GroupNameAr = "أسود تحت 12",
            OfferingNameEn = "Football Academy",
            OfferingNameAr = "أكاديمية كرة القدم",
            StartUtc = sessionStart,
            EndUtc = sessionStart.AddHours(1),
            TimeZoneId = "UTC",
            OccurrenceDate = DateOnly.FromDateTime(sessionStart),
            LocationMode = TrainingSessionLocationMode.InternalVenue,
        };
        academyDb.TrainingSessions.Add(session);
        academyDb.SessionCoaches.Add(
            new TrainingSessionCoach
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                SessionId = session.Id,
                StaffMemberId = personnelId,
                FullName = assignResult.Value.StaffFullName ?? "Coach",
            }
        );
        await academyDb.SaveChangesAsync();

        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.ArgAt<Guid>(0):N}");
        var notifier = new SessionLifecycleNotificationService(
            academyDb,
            notificationService,
            composite,
            userReader,
            NullLogger<SessionLifecycleNotificationService>.Instance,
            idEnc,
            tenantResolver
        );
        var reminders = await notifier.ProcessDueRemindersAsync(sessionStart.AddMinutes(-8));
        reminders.Should().Be(1);
    }

    private static ICurrentUser CreateTenantUser(
        Guid tenantId,
        Guid userId,
        params string[] permissions
    )
    {
        var user = Substitute.For<ICurrentUser>();
        user.Id.Returns(userId);
        user.TenantId.Returns(tenantId);
        user.IsAuthenticated.Returns(true);
        user.CanAccessTenant(tenantId).Returns(true);
        user.PermissionScopes.Returns(new Dictionary<string, string>());
        foreach (var permission in permissions)
        {
            user.HasPermission(permission).Returns(true);
            user.HasPermissionForTenant(permission, tenantId).Returns(true);
        }
        return user;
    }

    private static PostgreSqlHrmsDbContext CreateHrmsDb(ICurrentUser currentUser)
    {
        var options = new DbContextOptionsBuilder<PostgreSqlHrmsDbContext>()
            .UseInMemoryDatabase($"hrms-pd-{Guid.NewGuid():N}")
            .Options;
        return new PostgreSqlHrmsDbContext(
            options,
            new DatabaseOptions { Provider = "PostgreSql", Schema = "hrms" },
            currentUser
        );
    }

    private static PostgreSqlContactsDbContext CreateContactDb(ICurrentUser currentUser)
    {
        var options = new DbContextOptionsBuilder<PostgreSqlContactsDbContext>()
            .UseInMemoryDatabase($"pk-pd-{Guid.NewGuid():N}")
            .Options;
        return new PostgreSqlContactsDbContext(
            options,
            new DatabaseOptions { Provider = "PostgreSql", Schema = "contacts" },
            currentUser
        );
    }

    private static PostgreSqlAcademyDbContext CreateAcademyDb(ICurrentUser currentUser)
    {
        var options = new DbContextOptionsBuilder<PostgreSqlAcademyDbContext>()
            .UseInMemoryDatabase($"acad-pd-{Guid.NewGuid():N}")
            .Options;
        return new PostgreSqlAcademyDbContext(
            options,
            new DatabaseOptions { Provider = "PostgreSql", Schema = "academy" },
            currentUser
        );
    }
}
