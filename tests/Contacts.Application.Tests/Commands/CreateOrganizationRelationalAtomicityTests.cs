using System.Data;
using System.Data.Common;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Database;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NSubstitute;
using Contacts.Application.Abstractions;
using Contacts.Application.Commands;
using Contacts.Application.Queries;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Infrastructure.Persistence;
using Contacts.Infrastructure.Persistence.Repositories;

namespace Contacts.Application.Tests.Commands;

/// <summary>
/// Exercises the atomic Contact + Organization command against a relational database.
/// SQLite gives this test real FK and transaction behavior without Docker; PostgreSQL,
/// SQL Server, and Oracle migration/runtime validation remain separate release gates.
/// </summary>
public sealed class CreateOrganizationRelationalAtomicityTests
{
    [Fact]
    public async Task ProfileQuery_ReturnsSafeProjectionForOwningTenant()
    {
        var tenantId = Guid.NewGuid();
        await using var database = new PartyKernelSqliteTestDatabase();
        var contactId = await SeedOrganizationAsync(database, tenantId);

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt("encrypted-party-id").Returns(contactId);
        idEncryption.Encrypt(contactId).Returns("encrypted-party-id");
        var localizer = Substitute.For<ILocalizer>();

        await using var context = database.CreateContext(tenantId);
        var handler = CreateProfileHandler(context, idEncryption, localizer, tenantId);

        var result = await handler.Handle(
            new GetPartyProfileByIdQuery(contactId),
            CancellationToken.None
        );

        Assert.True(result.IsSuccess);
        Assert.Equal("encrypted-party-id", result.Value.Id);
        Assert.Equal("Organization", result.Value.Type);
        Assert.Equal("Trading Name", result.Value.DisplayName);
        Assert.Equal("Legal Name", result.Value.LegalName);
        Assert.Null(result.Value.FullName);
    }

    [Fact]
    public async Task ProfileQuery_ReturnsNotFoundForForeignTenantId()
    {
        var ownerTenantId = Guid.NewGuid();
        var foreignTenantId = Guid.NewGuid();
        await using var database = new PartyKernelSqliteTestDatabase();
        var contactId = await SeedOrganizationAsync(database, ownerTenantId);

        await using var context = database.CreateContext(foreignTenantId);
        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt("encrypted-party-id").Returns(contactId);
        var localizer = Substitute.For<ILocalizer>();
        localizer.NotFound(Arg.Any<string>()).Returns("Not found");

        var handler = CreateProfileHandler(context, idEncryption, localizer, foreignTenantId);

        var result = await handler.Handle(
            new GetPartyProfileByIdQuery(contactId),
            CancellationToken.None
        );

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.NotFound, result.Error.Code);
    }

    [Fact]
    public async Task UpdatePerson_PersistsCanonicalAndStructuredUnicodeNamesWithPartyDisplayAtomically()
    {
        var tenantId = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        var personId = Guid.NewGuid();
        await using var database = new PartyKernelSqliteTestDatabase();
        await using (var seed = database.CreateContext(tenantId))
        {
            seed.Contacts.Add(
                new Contact
                {
                    Id = contactId,
                    TenantId = tenantId,
                    Type = ContactType.Person,
                    DisplayName = "مريم",
                }
            );
            seed.PersonProfiles.Add(
                new PersonProfile
                {
                    Id = personId,
                    TenantId = tenantId,
                    ContactId = contactId,
                    FullName = "مريم",
                }
            );
            await seed.SaveChangesAsync();
        }

        await using (var updateContext = database.CreateContext(tenantId))
        {
            var currentUser = CreateCurrentUser(tenantId);
            var handler = new UpdatePersonCommandHandler(
                new ContactRepository(updateContext),
                new PartyPersonRepository(updateContext),
                new ContactsUnitOfWork(updateContext),
                currentUser,
                Substitute.For<ILocalizer>()
            );

            var currentVersion = await updateContext
                .Contacts.AsNoTracking()
                .Where(party => party.Id == contactId)
                .Select(party => party.RowVersion)
                .SingleAsync();
            var result = await handler.Handle(
                new UpdatePersonCommand(contactId, "مريم أحمد", null, "مريم", null, "أحمد")
                {
                    RowVersion = currentVersion,
                },
                CancellationToken.None
            );

            Assert.True(result.IsSuccess);
        }

        await using var verify = database.CreateContext(tenantId);
        var persistedPerson = await verify
            .PersonProfiles.AsNoTracking()
            .SingleAsync(x => x.Id == personId);
        var persistedParty = await verify.Contacts.AsNoTracking().SingleAsync(x => x.Id == contactId);
        Assert.Equal("مريم أحمد", persistedPerson.FullName);
        Assert.Equal("مريم", persistedPerson.GivenName);
        Assert.Equal("أحمد", persistedPerson.FamilyName);
        Assert.Equal("مريم أحمد", persistedParty.DisplayName);
        Assert.Null(persistedPerson.FirstName);
        Assert.Null(persistedPerson.LastName);

        var ids = Substitute.For<IIdEncryptionService>();
        ids.Encrypt(contactId).Returns("canonical-person-party-id");
        var profile = await CreateProfileHandler(
                verify,
                ids,
                Substitute.For<ILocalizer>(),
                tenantId
            )
            .Handle(new GetPartyProfileByIdQuery(contactId), CancellationToken.None);
        Assert.True(profile.IsSuccess);
        Assert.Equal("مريم أحمد", profile.Value.FullName);
        Assert.Equal("مريم أحمد", profile.Value.DisplayName);
    }

    [Fact]
    public async Task Handle_WhenOrganizationInsertFails_RollsBackPartyInsert()
    {
        var tenantId = Guid.NewGuid();
        await using var database = new PartyKernelSqliteTestDatabase();
        await using var context = database.CreateContext(
            tenantId,
            new FailOrganizationInsertInterceptor()
        );

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-party-id");

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .GetLimitAsync(
                tenantId,
                "Contacts.Contacts.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(-1);

        var handler = new CreateOrganizationCommandHandler(
            new ContactRepository(context),
            new PartyOrganizationRepository(context),
            new PartyOrganizationCreateReceiptRepository(context),
            new PartyTenantUsageStore(context, currentUser, new ContactsUnitOfWork(context)),
            new ContactsUnitOfWork(context),
            currentUser,
            featureChecker
        );

        var create = () =>
            handler.Handle(
                new CreateOrganizationCommand(
                    "Test Legal Name",
                    "Test Display Name",
                    "org-failure-key"
                ),
                CancellationToken.None
            );

        await Assert.ThrowsAsync<DbUpdateException>(create);

        await using var verificationContext = database.CreateContext(tenantId);
        Assert.Equal(0, await verificationContext.Contacts.IgnoreQueryFilters().CountAsync());
        Assert.Equal(
            0,
            await verificationContext.OrganizationProfiles.IgnoreQueryFilters().CountAsync()
        );
        Assert.Equal(
            0,
            await verificationContext
                .PartyOrganizationCreateReceipts.IgnoreQueryFilters()
                .CountAsync()
        );
        Assert.Equal(
            0,
            (await verificationContext.ContactTenantUsages.IgnoreQueryFilters().SingleAsync()).Used
        );
    }

    [Fact]
    public async Task CreateOrganization_SameKeyReplayReturnsOriginalEncryptedPartyAndCreatesNoSecondIdentity()
    {
        var tenantId = Guid.NewGuid();
        await using var database = new PartyKernelSqliteTestDatabase();
        var ids = Substitute.For<IIdEncryptionService>();
        ids.Encrypt(Arg.Any<Guid>()).Returns(call => $"encrypted:{call.Arg<Guid>():N}");
        var features = Substitute.For<IFeatureChecker>();
        features
            .GetLimitAsync(
                tenantId,
                "Contacts.Contacts.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(-1);

        async Task<Guid> CreateAsync()
        {
            await using var context = database.CreateContext(tenantId);
            var currentUser = CreateCurrentUser(tenantId);
            var unitOfWork = new ContactsUnitOfWork(context);
            var handler = new CreateOrganizationCommandHandler(
                new ContactRepository(context),
                new PartyOrganizationRepository(context),
                new PartyOrganizationCreateReceiptRepository(context),
                new PartyTenantUsageStore(context, currentUser, unitOfWork),
                unitOfWork,
                currentUser,
                features
            );
            var result = await handler.Handle(
                new CreateOrganizationCommand("Northstar LLC", "Northstar", "org-retry-key"),
                CancellationToken.None
            );
            Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Message : null);
            return result.Value;
        }

        var first = await CreateAsync();
        var replay = await CreateAsync();

        Assert.Equal(first, replay);
        Assert.NotEqual(Guid.Empty, replay);
        await using var verification = database.CreateContext(tenantId);
        Assert.Equal(
            1,
            await verification.Contacts.IgnoreQueryFilters().CountAsync(x => !x.IsDeleted)
        );
        Assert.Equal(
            1,
            await verification.OrganizationProfiles.IgnoreQueryFilters().CountAsync(x => !x.IsDeleted)
        );
        Assert.Equal(
            1,
            await verification.PartyOrganizationCreateReceipts.IgnoreQueryFilters().CountAsync()
        );
        Assert.Equal(
            1,
            (await verification.ContactTenantUsages.IgnoreQueryFilters().SingleAsync()).Used
        );
    }

    [Fact]
    public async Task CreateOrganization_ConcurrentSameKeyCommitsOneRootProfileReceiptAndQuotaSlot()
    {
        var tenantId = Guid.NewGuid();
        await using var database = new PartyKernelSqliteTestDatabase();
        await using (var seed = database.CreateContext(tenantId))
        {
            seed.ContactTenantUsages.Add(ContactTenantUsage.Initialize(tenantId, 0));
            await seed.SaveChangesAsync();
        }

        var ids = Substitute.For<IIdEncryptionService>();
        ids.Encrypt(Arg.Any<Guid>()).Returns(call => $"encrypted:{call.Arg<Guid>():N}");
        var features = Substitute.For<IFeatureChecker>();
        features
            .GetLimitAsync(
                tenantId,
                "Contacts.Contacts.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(-1);
        var saveBarrier = new CoordinatedSaves();

        async Task<Guid> CreateAsync(bool firstWriter)
        {
            await using var context = database.CreateContext(tenantId);
            var currentUser = CreateCurrentUser(tenantId);
            var unitOfWork = new CoordinatedUnitOfWork(
                new ContactsUnitOfWork(context),
                saveBarrier,
                firstWriter
            );
            var handler = new CreateOrganizationCommandHandler(
                new ContactRepository(context),
                new PartyOrganizationRepository(context),
                new PartyOrganizationCreateReceiptRepository(context),
                new PartyTenantUsageStore(context, currentUser, unitOfWork),
                unitOfWork,
                currentUser,
                features
            );
            var result = await handler.Handle(
                new CreateOrganizationCommand("Northstar LLC", "Northstar", "org-concurrent-key"),
                CancellationToken.None
            );
            Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Message : null);
            return result.Value;
        }

        var results = await Task.WhenAll(
            CreateAsync(firstWriter: true),
            CreateAsync(firstWriter: false)
        );

        Assert.Equal(results[0], results[1]);
        await using var verification = database.CreateContext(tenantId);
        Assert.Equal(
            1,
            await verification.Contacts.IgnoreQueryFilters().CountAsync(x => !x.IsDeleted)
        );
        Assert.Equal(
            1,
            await verification.OrganizationProfiles.IgnoreQueryFilters().CountAsync(x => !x.IsDeleted)
        );
        Assert.Equal(
            1,
            await verification.PartyOrganizationCreateReceipts.IgnoreQueryFilters().CountAsync()
        );
        Assert.Equal(
            1,
            (await verification.ContactTenantUsages.IgnoreQueryFilters().SingleAsync()).Used
        );
    }

    [Fact]
    public async Task CreatePerson_WhenProfileInsertFails_RollsBackPartyAndIdempotencyReceipt()
    {
        var tenantId = Guid.NewGuid();
        await using var database = new PartyKernelSqliteTestDatabase();
        await using var context = database.CreateContext(
            tenantId,
            new FailPersonInsertInterceptor()
        );
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        var idEncryption = Substitute.For<IIdEncryptionService>();
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .GetLimitAsync(
                tenantId,
                "Contacts.Contacts.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(-1);
        var handler = new CreatePersonCommandHandler(
            new ContactRepository(context),
            new PartyPersonRepository(context),
            new PartyPersonCreateReceiptRepository(context),
            new PartyTenantUsageStore(context, currentUser, new ContactsUnitOfWork(context)),
            new ContactsUnitOfWork(context),
            currentUser,
            featureChecker,
            Substitute.For<ILocalizer>()
        );

        await Assert.ThrowsAsync<DbUpdateException>(() =>
            handler.Handle(
                new CreatePersonCommand("أحمد", null, null, null, null, "retry-key"),
                CancellationToken.None
            )
        );

        await using var verificationContext = database.CreateContext(tenantId);
        Assert.Equal(0, await verificationContext.Contacts.IgnoreQueryFilters().CountAsync());
        Assert.Equal(0, await verificationContext.PersonProfiles.IgnoreQueryFilters().CountAsync());
        Assert.Equal(
            0,
            await verificationContext.PartyPersonCreateReceipts.IgnoreQueryFilters().CountAsync()
        );
        Assert.Equal(
            0,
            (await verificationContext.ContactTenantUsages.IgnoreQueryFilters().SingleAsync()).Used
        );
    }

    [Fact]
    public async Task CreatePartyPerson_ReturnsConflictWhenSoftDeletedSubtypeStillReservesPartyId()
    {
        var tenantId = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        await using var database = new PartyKernelSqliteTestDatabase();
        await using (var seed = database.CreateContext(tenantId))
        {
            seed.Contacts.Add(
                new Contact
                {
                    Id = contactId,
                    TenantId = tenantId,
                    Type = ContactType.Person,
                    DisplayName = "Person with retained profile",
                }
            );
            seed.PersonProfiles.Add(
                new PersonProfile
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    ContactId = contactId,
                    FullName = "Retained Person",
                    IsDeleted = true,
                }
            );
            await seed.SaveChangesAsync();
        }

        var currentUser = CreateCurrentUser(tenantId);
        await using (var context = database.CreateContext(tenantId))
        {
            var handler = new CreatePartyPersonCommandHandler(
                new PartyPersonRepository(context),
                new ContactRepository(context),
                new ContactsUnitOfWork(context),
                Substitute.For<ILocalizer>(),
                currentUser
            );

            var result = await handler.Handle(
                new CreatePartyPersonCommand(contactId, "New", "Profile", null, false),
                CancellationToken.None
            );

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorCodes.AlreadyExists, result.Error.Code);
        }

        await using var verification = database.CreateContext(tenantId);
        Assert.Equal(
            1,
            await verification
                .PersonProfiles.IgnoreQueryFilters()
                .CountAsync(x => x.TenantId == tenantId && x.ContactId == contactId)
        );

        var foreignTenantId = Guid.NewGuid();
        await using var foreignContext = database.CreateContext(foreignTenantId);
        Assert.False(
            await new PartyPersonRepository(foreignContext).ContactIdExistsAsync(
                contactId,
                foreignTenantId
            )
        );
    }

    [Fact]
    public async Task CreatePartyOrganization_ReturnsConflictWhenSoftDeletedSubtypeStillReservesPartyId()
    {
        var tenantId = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        await using var database = new PartyKernelSqliteTestDatabase();
        await using (var seed = database.CreateContext(tenantId))
        {
            seed.Contacts.Add(
                new Contact
                {
                    Id = contactId,
                    TenantId = tenantId,
                    Type = ContactType.Organization,
                    DisplayName = "Organization with retained profile",
                }
            );
            seed.OrganizationProfiles.Add(
                new OrganizationProfile
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    ContactId = contactId,
                    LegalName = "Retained Organization",
                    IsDeleted = true,
                }
            );
            await seed.SaveChangesAsync();
        }

        var currentUser = CreateCurrentUser(tenantId);
        await using (var context = database.CreateContext(tenantId))
        {
            var handler = new CreatePartyOrganizationCommandHandler(
                new PartyOrganizationRepository(context),
                new ContactRepository(context),
                new ContactsUnitOfWork(context),
                Substitute.For<ILocalizer>(),
                currentUser
            );

            var result = await handler.Handle(
                new CreatePartyOrganizationCommand(contactId, "New Legal Name", null),
                CancellationToken.None
            );

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorCodes.AlreadyExists, result.Error.Code);
        }

        await using var verification = database.CreateContext(tenantId);
        Assert.Equal(
            1,
            await verification
                .OrganizationProfiles.IgnoreQueryFilters()
                .CountAsync(x => x.TenantId == tenantId && x.ContactId == contactId)
        );

        var foreignTenantId = Guid.NewGuid();
        await using var foreignContext = database.CreateContext(foreignTenantId);
        Assert.False(
            await new PartyOrganizationRepository(foreignContext).ContactIdExistsAsync(
                contactId,
                foreignTenantId
            )
        );
    }

    [Fact]
    public async Task CreateContactPoint_WhenReceiptInsertFails_RollsBackContactPoint()
    {
        var tenantId = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        await using var database = new PartyKernelSqliteTestDatabase();
        await using (var seed = database.CreateContext(tenantId))
        {
            seed.Contacts.Add(
                new Contact
                {
                    Id = contactId,
                    TenantId = tenantId,
                    Type = ContactType.Person,
                    DisplayName = "ContactPoint atomicity fixture",
                }
            );
            await seed.SaveChangesAsync();
        }

        var currentUser = CreateCurrentUser(tenantId);
        await using (
            var context = database.CreateContext(
                tenantId,
                new FailContactPointReceiptInsertInterceptor()
            )
        )
        {
            var unitOfWork = new ContactsUnitOfWork(context);
            var handler = new CreateContactPointCommandHandler(
                new ContactPointRepository(context),
                new ContactPointCreateReceiptRepository(context),
                new ContactRepository(context),
                unitOfWork,
                Substitute.For<ILocalizer>(),
                currentUser
            );

            await Assert.ThrowsAsync<DbUpdateException>(() =>
                handler.Handle(
                    new CreateContactPointCommand(
                        contactId,
                        ContactPointType.Phone,
                        "+12025550142",
                        false,
                        "atomicity-key"
                    ),
                    CancellationToken.None
                )
            );
        }

        await using var verificationContext = database.CreateContext(tenantId);
        Assert.Equal(0, await verificationContext.ContactPoints.IgnoreQueryFilters().CountAsync());
        Assert.Equal(
            0,
            await verificationContext.ContactPointCreateReceipts.IgnoreQueryFilters().CountAsync()
        );
        Assert.Single(await verificationContext.Contacts.IgnoreQueryFilters().ToListAsync());
    }

    [Fact]
    public async Task PersonProfile_ReturnsCanonicalAndStructuredNamesWithoutExposingSensitiveFacts()
    {
        var tenantId = Guid.NewGuid();
        await using var database = new PartyKernelSqliteTestDatabase();
        var contactId = Guid.NewGuid();
        await using (var seed = database.CreateContext(tenantId))
        {
            seed.Contacts.Add(
                new Contact
                {
                    Id = contactId,
                    TenantId = tenantId,
                    Type = ContactType.Person,
                    DisplayName = "Display identity",
                }
            );
            seed.PersonProfiles.Add(
                new PersonProfile
                {
                    TenantId = tenantId,
                    ContactId = contactId,
                    FullName = "أحمد",
                    GivenName = "أحمد",
                    DateOfBirth = new DateTime(2000, 1, 1),
                    IsMinor = false,
                }
            );
            await seed.SaveChangesAsync();
        }

        var ids = Substitute.For<IIdEncryptionService>();
        ids.TryDecrypt("encrypted-party-id").Returns(contactId);
        ids.Encrypt(contactId).Returns("encrypted-party-id");
        await using var context = database.CreateContext(tenantId);
        var handler = CreateProfileHandler(context, ids, Substitute.For<ILocalizer>(), tenantId);

        var result = await handler.Handle(
            new GetPartyProfileByIdQuery(contactId),
            CancellationToken.None
        );

        Assert.True(result.IsSuccess);
        Assert.Equal("Person", result.Value.Type);
        Assert.Equal("Display identity", result.Value.DisplayName);
        Assert.Equal("أحمد", result.Value.FullName);
        Assert.Null(result.Value.LegalName);
    }

    [Fact]
    public async Task PersonProfile_ReturnsNotFoundForForeignTenantPartyId()
    {
        var ownerTenantId = Guid.NewGuid();
        var foreignTenantId = Guid.NewGuid();
        await using var database = new PartyKernelSqliteTestDatabase();
        var contactId = Guid.NewGuid();
        await using (var seed = database.CreateContext(ownerTenantId))
        {
            seed.Contacts.Add(
                new Contact
                {
                    Id = contactId,
                    TenantId = ownerTenantId,
                    Type = ContactType.Person,
                    DisplayName = "Private Identity",
                }
            );
            seed.PersonProfiles.Add(
                new PersonProfile
                {
                    TenantId = ownerTenantId,
                    ContactId = contactId,
                    FullName = "Private Identity",
                }
            );
            await seed.SaveChangesAsync();
        }

        var ids = Substitute.For<IIdEncryptionService>();
        ids.TryDecrypt("foreign-id").Returns(contactId);
        var localizer = Substitute.For<ILocalizer>();
        localizer.NotFound(Arg.Any<string>()).Returns("Not found");
        await using var context = database.CreateContext(foreignTenantId);
        var handler = CreateProfileHandler(context, ids, localizer, foreignTenantId);

        var result = await handler.Handle(
            new GetPartyProfileByIdQuery(contactId),
            CancellationToken.None
        );

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.NotFound, result.Error.Code);
    }

    [Fact]
    public async Task PersonDetailQuery_ReturnsNotFoundForForeignTenantPersonId()
    {
        var ownerTenantId = Guid.NewGuid();
        var foreignTenantId = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        var personId = Guid.NewGuid();
        await using var database = new PartyKernelSqliteTestDatabase();
        await using (var seed = database.CreateContext(ownerTenantId))
        {
            seed.Contacts.Add(
                new Contact
                {
                    Id = contactId,
                    TenantId = ownerTenantId,
                    Type = ContactType.Person,
                    DisplayName = "Private Identity",
                }
            );
            seed.PersonProfiles.Add(
                new PersonProfile
                {
                    Id = personId,
                    TenantId = ownerTenantId,
                    ContactId = contactId,
                    FullName = "Private Identity",
                }
            );
            await seed.SaveChangesAsync();
        }

        await using var foreignContext = database.CreateContext(foreignTenantId);
        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt("encrypted-person-id").Returns(personId);
        var localizer = Substitute.For<ILocalizer>();
        localizer.NotFound(Arg.Any<string>()).Returns("Not found");
        var handler = new GetPartyPersonByIdQueryHandler(
            new PartyPersonRepository(foreignContext),
            new AstraFlow.Mapper.SecureIdMapper(new AstraFlow.Testing.TestSecureIdCodec()),
            localizer
        );

        var result = await handler.Handle(
            new GetPartyPersonByIdQuery(personId),
            CancellationToken.None
        );

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.NotFound, result.Error.Code);
    }

    [Fact]
    public async Task CreatePerson_RetryWithSameKeyAndPayloadReplaysOneEncryptedPartyId()
    {
        var tenantId = Guid.NewGuid();
        await using var database = new PartyKernelSqliteTestDatabase();
        var ids = Substitute.For<IIdEncryptionService>();
        ids.Encrypt(Arg.Any<Guid>()).Returns(call => $"encrypted:{call.Arg<Guid>()}");
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .GetLimitAsync(
                tenantId,
                "Contacts.Contacts.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(-1);

        async Task<Guid> CreateAsync()
        {
            await using var context = database.CreateContext(tenantId);
            var currentUser = Substitute.For<ICurrentUser>();
            currentUser.TenantId.Returns(tenantId);
            var handler = new CreatePersonCommandHandler(
                new ContactRepository(context),
                new PartyPersonRepository(context),
                new PartyPersonCreateReceiptRepository(context),
                new PartyTenantUsageStore(context, currentUser, new ContactsUnitOfWork(context)),
                new ContactsUnitOfWork(context),
                currentUser,
                featureChecker,
                Substitute.For<ILocalizer>()
            );
            var result = await handler.Handle(
                new CreatePersonCommand("أحمد", null, null, null, null, "stable-retry-key"),
                CancellationToken.None
            );
            Assert.True(result.IsSuccess);
            return result.Value;
        }

        var original = await CreateAsync();
        var retry = await CreateAsync();

        Assert.Equal(original, retry);
        await using var verificationContext = database.CreateContext(tenantId);
        Assert.Equal(1, await verificationContext.Contacts.IgnoreQueryFilters().CountAsync());
        Assert.Equal(1, await verificationContext.PersonProfiles.IgnoreQueryFilters().CountAsync());
        Assert.Equal(
            1,
            await verificationContext.PartyPersonCreateReceipts.IgnoreQueryFilters().CountAsync()
        );
        Assert.Equal(
            1,
            (await verificationContext.ContactTenantUsages.IgnoreQueryFilters().SingleAsync()).Used
        );
    }

    [Fact]
    public async Task CreatePerson_DifferentKeysAllowDistinctPeopleWithTheSameName()
    {
        var tenantId = Guid.NewGuid();
        await using var database = new PartyKernelSqliteTestDatabase();
        var ids = Substitute.For<IIdEncryptionService>();
        ids.Encrypt(Arg.Any<Guid>()).Returns(call => $"encrypted:{call.Arg<Guid>()}");
        var features = Substitute.For<IFeatureChecker>();
        features
            .GetLimitAsync(
                tenantId,
                "Contacts.Contacts.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(-1);

        async Task<Guid> CreateAsync(string key)
        {
            await using var context = database.CreateContext(tenantId);
            var currentUser = CreateCurrentUser(tenantId);
            var unitOfWork = new ContactsUnitOfWork(context);
            var handler = new CreatePersonCommandHandler(
                new ContactRepository(context),
                new PartyPersonRepository(context),
                new PartyPersonCreateReceiptRepository(context),
                new PartyTenantUsageStore(context, currentUser, unitOfWork),
                unitOfWork,
                currentUser,
                features,
                Substitute.For<ILocalizer>()
            );
            var result = await handler.Handle(
                new CreatePersonCommand("Same Name", null, null, null, null, key),
                CancellationToken.None
            );
            Assert.True(result.IsSuccess);
            return result.Value;
        }

        var firstId = await CreateAsync("same-name-first-intent");
        var secondId = await CreateAsync("same-name-second-intent");

        Assert.NotEqual(firstId, secondId);
        await using var verificationContext = database.CreateContext(tenantId);
        Assert.Equal(2, await verificationContext.Contacts.IgnoreQueryFilters().CountAsync());
        Assert.Equal(2, await verificationContext.PersonProfiles.IgnoreQueryFilters().CountAsync());
    }

    [Fact]
    public async Task CreatePerson_ReusingKeyWithDifferentPayloadReturnsConflictWithoutSecondParty()
    {
        var tenantId = Guid.NewGuid();
        await using var database = new PartyKernelSqliteTestDatabase();
        var ids = Substitute.For<IIdEncryptionService>();
        ids.Encrypt(Arg.Any<Guid>()).Returns(call => $"encrypted:{call.Arg<Guid>()}");
        var features = Substitute.For<IFeatureChecker>();
        features
            .GetLimitAsync(
                tenantId,
                "Contacts.Contacts.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(-1);

        async Task<Result<Guid>> CreateAsync(string fullName)
        {
            await using var context = database.CreateContext(tenantId);
            var currentUser = CreateCurrentUser(tenantId);
            var unitOfWork = new ContactsUnitOfWork(context);
            var handler = new CreatePersonCommandHandler(
                new ContactRepository(context),
                new PartyPersonRepository(context),
                new PartyPersonCreateReceiptRepository(context),
                new PartyTenantUsageStore(context, currentUser, unitOfWork),
                unitOfWork,
                currentUser,
                features,
                Substitute.For<ILocalizer>()
            );
            return await handler.Handle(
                new CreatePersonCommand(fullName, null, null, null, null, "reused-intent-key"),
                CancellationToken.None
            );
        }

        Assert.True((await CreateAsync("First Name")).IsSuccess);

        var conflict = await CreateAsync("Different Name");

        Assert.True(conflict.IsFailure);
        Assert.Equal(ErrorCodes.AlreadyExists, conflict.Error.Code);
        await using var verificationContext = database.CreateContext(tenantId);
        Assert.Equal(1, await verificationContext.Contacts.IgnoreQueryFilters().CountAsync());
        Assert.Equal(1, await verificationContext.PersonProfiles.IgnoreQueryFilters().CountAsync());
    }

    [Fact]
    public async Task PartyQuota_ConcurrentLastSlotReservationsCannotBothCommit()
    {
        var tenantId = Guid.NewGuid();
        await using var database = new PartyKernelSqliteTestDatabase();
        await using var firstContext = database.CreateContext(tenantId);
        await using var secondContext = database.CreateContext(tenantId);
        var firstUser = CreateCurrentUser(tenantId);
        var secondUser = CreateCurrentUser(tenantId);
        var firstStore = new PartyTenantUsageStore(
            firstContext,
            firstUser,
            new ContactsUnitOfWork(firstContext)
        );
        var secondStore = new PartyTenantUsageStore(
            secondContext,
            secondUser,
            new ContactsUnitOfWork(secondContext)
        );

        Assert.True(await firstStore.TryReserveAsync(tenantId, 1));
        Assert.True(await secondStore.TryReserveAsync(tenantId, 1));

        AddPerson(firstContext, tenantId, "First Person");
        AddPerson(secondContext, tenantId, "Second Person");
        Assert.Equal(
            ContactCreateSaveOutcome.Saved,
            await new ContactsUnitOfWork(firstContext).SaveContactCreateChangesAsync()
        );

        Assert.Equal(
            ContactCreateSaveOutcome.QuotaChangedConcurrently,
            await new ContactsUnitOfWork(secondContext).SaveContactCreateChangesAsync()
        );

        await using var verificationContext = database.CreateContext(tenantId);
        Assert.Equal(
            1,
            await verificationContext.Contacts.IgnoreQueryFilters().CountAsync(x => !x.IsDeleted)
        );
        Assert.Equal(1, await verificationContext.PersonProfiles.IgnoreQueryFilters().CountAsync());
        Assert.Equal(
            1,
            (await verificationContext.ContactTenantUsages.IgnoreQueryFilters().SingleAsync()).Used
        );
    }

    [Fact]
    public async Task PartyCreateUnitOfWork_DoesNotTranslateUnrelatedConcurrencyFailures()
    {
        var tenantId = Guid.NewGuid();
        await using var database = new PartyKernelSqliteTestDatabase();
        await using var context = database.CreateContext(
            tenantId,
            new UnrelatedConcurrencyInterceptor()
        );
        context.Contacts.Add(
            new Contact
            {
                TenantId = tenantId,
                Type = ContactType.Person,
                DisplayName = "Concurrency fixture",
            }
        );

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() =>
            new ContactsUnitOfWork(context).SaveContactCreateChangesAsync()
        );
    }

    [Fact]
    public async Task CreatePerson_SameKeyRetryAtFullQuotaReturnsOriginalEncryptedId()
    {
        var tenantId = Guid.NewGuid();
        await using var database = new PartyKernelSqliteTestDatabase();
        await using var context = database.CreateContext(tenantId);
        var currentUser = CreateCurrentUser(tenantId);
        var ids = Substitute.For<IIdEncryptionService>();
        ids.Encrypt(Arg.Any<Guid>()).Returns(call => $"encrypted:{call.Arg<Guid>():N}");
        var features = Substitute.For<IFeatureChecker>();
        features
            .GetLimitAsync(
                tenantId,
                "Contacts.Contacts.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(1);
        var unitOfWork = new ContactsUnitOfWork(context);
        var handler = new CreatePersonCommandHandler(
            new ContactRepository(context),
            new PartyPersonRepository(context),
            new PartyPersonCreateReceiptRepository(context),
            new PartyTenantUsageStore(context, currentUser, unitOfWork),
            unitOfWork,
            currentUser,
            features,
            Substitute.For<ILocalizer>()
        );
        var command = new CreatePersonCommand(
            "Mariam",
            null,
            null,
            null,
            null,
            "quota-boundary-key"
        );

        var created = await handler.Handle(command, CancellationToken.None);
        var replay = await handler.Handle(command, CancellationToken.None);

        Assert.True(created.IsSuccess);
        Assert.True(replay.IsSuccess);
        Assert.Equal(created.Value, replay.Value);
        Assert.Equal(1, await context.Contacts.IgnoreQueryFilters().CountAsync(x => !x.IsDeleted));
        Assert.Equal(1, (await context.ContactTenantUsages.IgnoreQueryFilters().SingleAsync()).Used);
    }

    [Theory]
    [InlineData(ContactType.Person)]
    [InlineData(ContactType.Organization)]
    public async Task SoftDeletedParty_HidesActiveSubtypeFromIdListAndProfileLookups(ContactType type)
    {
        var tenantId = Guid.NewGuid();
        await using var database = new PartyKernelSqliteTestDatabase();
        var contactId = Guid.NewGuid();
        var childId = Guid.NewGuid();
        await using (var seed = database.CreateContext(tenantId))
        {
            seed.Contacts.Add(
                new Contact
                {
                    Id = contactId,
                    TenantId = tenantId,
                    Type = type,
                    DisplayName = "Archived identity",
                    IsDeleted = true,
                }
            );
            if (type == ContactType.Person)
            {
                seed.PersonProfiles.Add(
                    new PersonProfile
                    {
                        Id = childId,
                        TenantId = tenantId,
                        ContactId = contactId,
                        FullName = "Hidden person",
                    }
                );
            }
            else
            {
                seed.OrganizationProfiles.Add(
                    new OrganizationProfile
                    {
                        Id = childId,
                        TenantId = tenantId,
                        ContactId = contactId,
                        LegalName = "Hidden org",
                    }
                );
            }

            await seed.SaveChangesAsync();
        }

        await using (var context = database.CreateContext(tenantId))
        {
            if (type == ContactType.Person)
            {
                var repository = new PartyPersonRepository(context);
                Assert.Null(await repository.GetByIdAsync(childId));
                Assert.Null(await repository.GetByContactIdAsync(contactId));
                Assert.Empty((await repository.GetPagedAsync(1, 20)).Items);
            }
            else
            {
                var repository = new PartyOrganizationRepository(context);
                Assert.Null(await repository.GetByIdAsync(childId));
                Assert.Null(await repository.GetByContactIdAsync(contactId));
                Assert.Empty((await repository.GetPagedAsync(1, 20)).Items);
            }

            Assert.True(
                await context
                    .Contacts.IgnoreQueryFilters()
                    .AnyAsync(party => party.Id == contactId && party.IsDeleted)
            );
        }

        await using (var restoredContext = database.CreateContext(tenantId))
        {
            var root = await restoredContext
                .Contacts.IgnoreQueryFilters()
                .SingleAsync(party => party.Id == contactId);
            root.IsDeleted = false;
            await restoredContext.SaveChangesAsync();
        }

        await using var afterRestore = database.CreateContext(tenantId);
        Assert.Equal(
            1,
            type == ContactType.Person
                ? (await new PartyPersonRepository(afterRestore).GetPagedAsync(1, 20)).Items.Count
                : (await new PartyOrganizationRepository(afterRestore).GetPagedAsync(1, 20))
                    .Items
                    .Count
        );
    }

    [Fact]
    public async Task CreatePerson_ConcurrentSameKeyReplaysOneEncryptedPartyIdAndOneIdentity()
    {
        var tenantId = Guid.NewGuid();
        await using var database = new PartyKernelSqliteTestDatabase();
        await using (var seed = database.CreateContext(tenantId))
        {
            seed.ContactTenantUsages.Add(ContactTenantUsage.Initialize(tenantId, 0));
            await seed.SaveChangesAsync();
        }

        var ids = Substitute.For<IIdEncryptionService>();
        ids.Encrypt(Arg.Any<Guid>()).Returns(call => $"encrypted:{call.Arg<Guid>():N}");
        var features = Substitute.For<IFeatureChecker>();
        features
            .GetLimitAsync(
                tenantId,
                "Contacts.Contacts.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(-1);
        var saveBarrier = new CoordinatedSaves();

        async Task<Guid> CreateAsync(bool firstWriter)
        {
            await using var context = database.CreateContext(tenantId);
            var currentUser = CreateCurrentUser(tenantId);
            var unitOfWork = new CoordinatedUnitOfWork(
                new ContactsUnitOfWork(context),
                saveBarrier,
                firstWriter
            );
            var handler = new CreatePersonCommandHandler(
                new ContactRepository(context),
                new PartyPersonRepository(context),
                new PartyPersonCreateReceiptRepository(context),
                new PartyTenantUsageStore(context, currentUser, unitOfWork),
                unitOfWork,
                currentUser,
                features,
                Substitute.For<ILocalizer>()
            );

            var result = await handler.Handle(
                new CreatePersonCommand(
                    "Same Concurrent Person",
                    null,
                    null,
                    null,
                    null,
                    "concurrent-same-key"
                ),
                CancellationToken.None
            );
            Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Message : null);
            return result.Value;
        }

        var results = await Task.WhenAll(
            CreateAsync(firstWriter: true),
            CreateAsync(firstWriter: false)
        );

        Assert.Equal(results[0], results[1]);
        await using var verification = database.CreateContext(tenantId);
        Assert.Equal(
            1,
            await verification.Contacts.IgnoreQueryFilters().CountAsync(x => !x.IsDeleted)
        );
        Assert.Equal(1, await verification.PersonProfiles.IgnoreQueryFilters().CountAsync());
        Assert.Equal(
            1,
            await verification.PartyPersonCreateReceipts.IgnoreQueryFilters().CountAsync()
        );
        Assert.Equal(
            1,
            (await verification.ContactTenantUsages.IgnoreQueryFilters().SingleAsync()).Used
        );
    }

    [Fact]
    public async Task PartyQuota_InitializesFromExistingActivePartyRows()
    {
        var tenantId = Guid.NewGuid();
        await using var database = new PartyKernelSqliteTestDatabase();
        await using (var seed = database.CreateContext(tenantId))
        {
            seed.Contacts.Add(
                new Contact
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    Type = ContactType.Organization,
                    DisplayName = "Existing Contact",
                }
            );
            await seed.SaveChangesAsync();
        }

        await using var context = database.CreateContext(tenantId);
        var store = new PartyTenantUsageStore(
            context,
            CreateCurrentUser(tenantId),
            new ContactsUnitOfWork(context)
        );

        Assert.False(await store.TryReserveAsync(tenantId, 1));
        Assert.Equal(1, (await context.ContactTenantUsages.IgnoreQueryFilters().SingleAsync()).Used);
        Assert.Equal(1, await context.Contacts.IgnoreQueryFilters().CountAsync(x => !x.IsDeleted));
    }

    [Fact]
    public async Task PartySoftDelete_ReleasesTenantQuotaInSameSave()
    {
        var tenantId = Guid.NewGuid();
        await using var database = new PartyKernelSqliteTestDatabase();
        var contactId = Guid.NewGuid();
        await using (var seed = database.CreateContext(tenantId))
        {
            seed.Contacts.Add(
                new Contact
                {
                    Id = contactId,
                    TenantId = tenantId,
                    Type = ContactType.Organization,
                    DisplayName = "Contact to delete",
                }
            );
            seed.ContactTenantUsages.Add(ContactTenantUsage.Initialize(tenantId, 1));
            await seed.SaveChangesAsync();
        }

        await using (var context = database.CreateContext(tenantId))
        {
            var ids = Substitute.For<IIdEncryptionService>();
            ids.TryDecrypt("party-id").Returns(contactId);
            var handler = new DeleteContactCommandHandler(
                new ContactRepository(context),
                new ContactsUnitOfWork(context),
                Substitute.For<ILocalizer>(),
                new PartyTenantUsageStore(
                    context,
                    CreateCurrentUser(tenantId),
                    new ContactsUnitOfWork(context)
                ),
                CreateCurrentUser(tenantId)
            );

            var result = await handler.Handle(
                new DeleteContactCommand(contactId),
                CancellationToken.None
            );
            Assert.True(result.IsSuccess);
        }

        await using var verificationContext = database.CreateContext(tenantId);
        Assert.Equal(
            0,
            (await verificationContext.ContactTenantUsages.IgnoreQueryFilters().SingleAsync()).Used
        );
        Assert.True(
            (await verificationContext.Contacts.IgnoreQueryFilters().SingleAsync()).IsDeleted
        );
    }

    [Fact]
    public async Task PersonRootDelete_HidesSubtypeAndRepeatedDeleteDoesNotReleaseQuotaAgain()
    {
        var tenantId = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        var personId = Guid.NewGuid();
        await using var database = new PartyKernelSqliteTestDatabase();
        await using (var seed = database.CreateContext(tenantId))
        {
            seed.Contacts.Add(
                new Contact
                {
                    Id = contactId,
                    TenantId = tenantId,
                    Type = ContactType.Person,
                    DisplayName = "Mariam",
                }
            );
            seed.PersonProfiles.Add(
                new PersonProfile
                {
                    Id = personId,
                    TenantId = tenantId,
                    ContactId = contactId,
                    FullName = "مريم",
                }
            );
            seed.ContactTenantUsages.Add(ContactTenantUsage.Initialize(tenantId, 1));
            await seed.SaveChangesAsync();
        }

        var ids = Substitute.For<IIdEncryptionService>();
        ids.TryDecrypt("party-id").Returns(contactId);
        async Task<Core.Application.Common.Result> DeleteAsync()
        {
            await using var context = database.CreateContext(tenantId);
            var currentUser = CreateCurrentUser(tenantId);
            var unitOfWork = new ContactsUnitOfWork(context);
            var handler = new DeleteContactCommandHandler(
                new ContactRepository(context),
                unitOfWork,
                Substitute.For<ILocalizer>(),
                new PartyTenantUsageStore(context, currentUser, unitOfWork),
                currentUser
            );
            return await handler.Handle(new DeleteContactCommand(contactId), CancellationToken.None);
        }

        var firstDelete = await DeleteAsync();
        var repeatedDelete = await DeleteAsync();
        Assert.True(firstDelete.IsSuccess);
        Assert.False(repeatedDelete.IsSuccess);
        Assert.Equal(ErrorCodes.NotFound, repeatedDelete.Error.Code);

        await using var verification = database.CreateContext(tenantId);
        Assert.Null(await new PartyPersonRepository(verification).GetByIdAsync(personId));
        Assert.True(
            await verification
                .Contacts.IgnoreQueryFilters()
                .AnyAsync(party => party.Id == contactId && party.IsDeleted)
        );
        Assert.True(
            await verification
                .PersonProfiles.IgnoreQueryFilters()
                .AnyAsync(person => person.Id == personId && !person.IsDeleted)
        );
        Assert.Equal(
            0,
            (await verification.ContactTenantUsages.IgnoreQueryFilters().SingleAsync()).Used
        );
    }

    [Fact]
    public async Task IdempotencyReceipt_UniqueTenantKeyRejectsSecondDurableParty()
    {
        var tenantId = Guid.NewGuid();
        await using var database = new PartyKernelSqliteTestDatabase();
        var firstPartyId = Guid.NewGuid();
        var secondPartyId = Guid.NewGuid();
        await using (var seed = database.CreateContext(tenantId))
        {
            seed.Contacts.AddRange(
                new Contact
                {
                    Id = firstPartyId,
                    TenantId = tenantId,
                    Type = ContactType.Person,
                    DisplayName = "Same Name",
                },
                new Contact
                {
                    Id = secondPartyId,
                    TenantId = tenantId,
                    Type = ContactType.Person,
                    DisplayName = "Same Name",
                }
            );
            await seed.SaveChangesAsync();
        }

        await using (var firstWrite = database.CreateContext(tenantId))
        {
            firstWrite.PartyPersonCreateReceipts.Add(
                new PersonProfileCreateReceipt
                {
                    TenantId = tenantId,
                    KeyHash = "same-key-hash",
                    RequestHash = "payload-one",
                    ContactId = firstPartyId,
                }
            );
            await firstWrite.SaveChangesAsync();
        }

        await using (var duplicateWrite = database.CreateContext(tenantId))
        {
            duplicateWrite.PartyPersonCreateReceipts.Add(
                new PersonProfileCreateReceipt
                {
                    TenantId = tenantId,
                    KeyHash = "same-key-hash",
                    RequestHash = "payload-one",
                    ContactId = secondPartyId,
                }
            );
            await Assert.ThrowsAsync<DbUpdateException>(() => duplicateWrite.SaveChangesAsync());
        }

        await using var verify = database.CreateContext(tenantId);
        Assert.Equal(1, await verify.PartyPersonCreateReceipts.IgnoreQueryFilters().CountAsync());
        Assert.Equal(2, await verify.Contacts.IgnoreQueryFilters().CountAsync());
    }

    [Theory]
    [InlineData("أحمد")]
    [InlineData("John Smith")]
    [InlineData("X")]
    [InlineData("李小龍")]
    public async Task CreatePerson_RoundTripsFullNameExactlyThroughRelationalStore(string fullName)
    {
        var tenantId = Guid.NewGuid();
        await using var database = new PartyKernelSqliteTestDatabase();
        await using var context = database.CreateContext(tenantId);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .GetLimitAsync(
                tenantId,
                "Contacts.Contacts.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(-1);
        var ids = Substitute.For<IIdEncryptionService>();
        ids.Encrypt(Arg.Any<Guid>()).Returns("encrypted-party-id");
        var handler = new CreatePersonCommandHandler(
            new ContactRepository(context),
            new PartyPersonRepository(context),
            new PartyPersonCreateReceiptRepository(context),
            new PartyTenantUsageStore(context, currentUser, new ContactsUnitOfWork(context)),
            new ContactsUnitOfWork(context),
            currentUser,
            featureChecker,
            Substitute.For<ILocalizer>()
        );

        var result = await handler.Handle(
            new CreatePersonCommand(fullName, null, null, null, null, $"key-{Guid.NewGuid():N}"),
            CancellationToken.None
        );

        Assert.True(result.IsSuccess);
        var person = await context
            .PersonProfiles.IgnoreQueryFilters()
            .SingleAsync(x => x.FullName == fullName);
        var party = await context
            .Contacts.IgnoreQueryFilters()
            .SingleAsync(x => x.Id == person.ContactId);
        Assert.Equal(fullName, person.FullName);
        Assert.Equal(fullName, party.DisplayName);
        Assert.Null(person.FirstName);
        Assert.Null(person.LastName);
        Assert.Null(person.FamilyName);
    }

    private static GetPartyProfileByIdQueryHandler CreateProfileHandler(
        ContactsDbContext context,
        IIdEncryptionService ids,
        ILocalizer localizer,
        Guid tenantId
    )
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.HasPermissionForTenant("person-profiles.view", tenantId).Returns(true);
        currentUser.HasPermissionForTenant("organization-profiles.view", tenantId).Returns(true);
        var restrictions = Substitute.For<IRestrictedFieldsResolver>();
        restrictions
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        return new GetPartyProfileByIdQueryHandler(
            new ContactRepository(context),
            new PartyPersonRepository(context),
            new PartyOrganizationRepository(context),
            ids,
            currentUser,
            restrictions,
            localizer
        );
    }

    private static async Task<Guid> SeedOrganizationAsync(
        PartyKernelSqliteTestDatabase database,
        Guid tenantId
    )
    {
        await using var context = database.CreateContext(tenantId);
        var contactId = Guid.NewGuid();
        context.Contacts.Add(
            new Contact
            {
                Id = contactId,
                TenantId = tenantId,
                Type = ContactType.Organization,
                DisplayName = "Trading Name",
            }
        );
        context.OrganizationProfiles.Add(
            new OrganizationProfile
            {
                TenantId = tenantId,
                ContactId = contactId,
                LegalName = "Legal Name",
            }
        );
        await context.SaveChangesAsync();
        return contactId;
    }

    private static ICurrentUser CreateCurrentUser(Guid tenantId)
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        return currentUser;
    }

    private static void AddPerson(ContactsDbContext context, Guid tenantId, string fullName)
    {
        var contactId = Guid.NewGuid();
        context.Contacts.Add(
            new Contact
            {
                Id = contactId,
                TenantId = tenantId,
                Type = ContactType.Person,
                DisplayName = fullName,
            }
        );
        context.PersonProfiles.Add(
            new PersonProfile
            {
                TenantId = tenantId,
                ContactId = contactId,
                FullName = fullName,
            }
        );
    }

    private sealed class CoordinatedSaves
    {
        private readonly TaskCompletionSource _bothReady = new(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        private readonly TaskCompletionSource _firstSaved = new(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        private int _arrivals;

        public async Task WaitUntilBothReadyAsync(bool firstWriter, CancellationToken ct)
        {
            if (Interlocked.Increment(ref _arrivals) == 2)
            {
                _bothReady.TrySetResult();
            }

            await _bothReady.Task.WaitAsync(ct);
            if (!firstWriter)
            {
                await _firstSaved.Task.WaitAsync(ct);
            }
        }

        public void FirstWriterSaved() => _firstSaved.TrySetResult();
    }

    private sealed class CoordinatedUnitOfWork(
        IContactsUnitOfWork inner,
        CoordinatedSaves coordination,
        bool firstWriter
    ) : IContactsUnitOfWork
    {
        public async Task<ContactCreateSaveOutcome> SaveContactCreateChangesAsync(
            CancellationToken ct = default
        )
        {
            await coordination.WaitUntilBothReadyAsync(firstWriter, ct);
            try
            {
                return await inner.SaveContactCreateChangesAsync(ct);
            }
            finally
            {
                if (firstWriter)
                {
                    coordination.FirstWriterSaved();
                }
            }
        }

        public async Task<ContactUpdateSaveOutcome> SaveContactUpdateChangesAsync(
            CancellationToken ct = default
        )
        {
            await coordination.WaitUntilBothReadyAsync(firstWriter, ct);
            try
            {
                return await inner.SaveContactUpdateChangesAsync(ct);
            }
            finally
            {
                if (firstWriter)
                {
                    coordination.FirstWriterSaved();
                }
            }
        }

        public async Task<int> SaveChangesAsync(CancellationToken ct = default)
        {
            await coordination.WaitUntilBothReadyAsync(firstWriter, ct);
            try
            {
                return await inner.SaveChangesAsync(ct);
            }
            finally
            {
                if (firstWriter)
                {
                    coordination.FirstWriterSaved();
                }
            }
        }

        public Task BeginTransactionAsync(CancellationToken ct = default) =>
            inner.BeginTransactionAsync(ct);

        public Task BeginTransactionAsync(
            IsolationLevel isolationLevel,
            CancellationToken ct = default
        ) => inner.BeginTransactionAsync(isolationLevel, ct);

        public Task CommitTransactionAsync(CancellationToken ct = default) =>
            inner.CommitTransactionAsync(ct);

        public Task RollbackTransactionAsync(CancellationToken ct = default) =>
            inner.RollbackTransactionAsync(ct);

        public Task ExecuteInTransactionAsync(
            Func<CancellationToken, Task> operation,
            CancellationToken ct = default
        ) => inner.ExecuteInTransactionAsync(operation, ct);

        public Task<T> ExecuteInTransactionAsync<T>(
            Func<CancellationToken, Task<T>> operation,
            CancellationToken ct = default
        ) => inner.ExecuteInTransactionAsync(operation, ct);

        public void Dispose() => inner.Dispose();

        public ValueTask DisposeAsync() => inner.DisposeAsync();
    }

    private sealed class PartyKernelSqliteTestDatabase : IAsyncDisposable
    {
        private readonly SqliteConnection _keepAlive;
        private readonly string _connectionString;

        public PartyKernelSqliteTestDatabase()
        {
            _connectionString =
                $"Data Source=file:party-atomic-{Guid.NewGuid():N}?mode=memory&cache=shared";
            _keepAlive = new SqliteConnection(_connectionString);
            _keepAlive.Open();

            using var context = CreateContext(Guid.Empty);
            context.Database.EnsureCreated();
        }

        public ContactsDbContext CreateContext(Guid tenantId, IInterceptor? interceptor = null)
        {
            var optionsBuilder =
                new DbContextOptionsBuilder<PartyKernelSqliteDbContext>().UseSqlite(
                    _connectionString
                );

            if (interceptor is not null)
            {
                optionsBuilder.AddInterceptors(interceptor);
            }

            var currentUser = Substitute.For<ICurrentUser>();
            currentUser.TenantId.Returns(tenantId);
            currentUser.EffectiveTenantId.Returns(tenantId);

            return new PartyKernelSqliteDbContext(
                optionsBuilder.Options,
                new DatabaseOptions { Provider = "PostgreSql" },
                currentUser
            );
        }

        public ValueTask DisposeAsync() => _keepAlive.DisposeAsync();
    }

    private sealed class PartyKernelSqliteDbContext(
        DbContextOptions<PartyKernelSqliteDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser currentUser
    ) : ContactsDbContext(options, databaseOptions, currentUser)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                var rowVersion = entityType.FindProperty("RowVersion");
                if (rowVersion is not null && rowVersion.ClrType == typeof(byte[]))
                {
                    rowVersion.ValueGenerated = Microsoft
                        .EntityFrameworkCore
                        .Metadata
                        .ValueGenerated
                        .Never;
                    rowVersion.SetDefaultValue(new byte[] { 1, 0, 0, 0, 0, 0, 0, 0 });
                }
            }
        }
    }

    private sealed class FailOrganizationInsertInterceptor : DbCommandInterceptor
    {
        public override InterceptionResult<DbDataReader> ReaderExecuting(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result
        )
        {
            ThrowForOrganizationInsert(command);
            return result;
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default
        )
        {
            ThrowForOrganizationInsert(command);
            return ValueTask.FromResult(result);
        }

        public override InterceptionResult<int> NonQueryExecuting(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result
        )
        {
            ThrowForOrganizationInsert(command);
            return result;
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            ThrowForOrganizationInsert(command);
            return ValueTask.FromResult(result);
        }

        private static void ThrowForOrganizationInsert(DbCommand command)
        {
            if (
                command.CommandText.Contains(
                    "party_organizations",
                    StringComparison.OrdinalIgnoreCase
                )
                || command.CommandText.Contains(
                    "OrganizationProfiles",
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                throw new InvalidOperationException("Injected organization insert failure.");
            }
        }
    }

    private sealed class FailPersonInsertInterceptor : DbCommandInterceptor
    {
        public override InterceptionResult<DbDataReader> ReaderExecuting(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result
        )
        {
            ThrowForPersonInsert(command);
            return result;
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default
        )
        {
            ThrowForPersonInsert(command);
            return ValueTask.FromResult(result);
        }

        public override InterceptionResult<int> NonQueryExecuting(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result
        )
        {
            ThrowForPersonInsert(command);
            return result;
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            ThrowForPersonInsert(command);
            return ValueTask.FromResult(result);
        }

        private static void ThrowForPersonInsert(DbCommand command)
        {
            if (
                command.CommandText.Contains("party_people", StringComparison.OrdinalIgnoreCase)
                || command.CommandText.Contains("PersonProfiles", StringComparison.OrdinalIgnoreCase)
            )
            {
                throw new InvalidOperationException("Injected Person profile insert failure.");
            }
        }
    }

    private sealed class FailContactPointReceiptInsertInterceptor : DbCommandInterceptor
    {
        public override InterceptionResult<DbDataReader> ReaderExecuting(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result
        )
        {
            ThrowForReceiptInsert(command);
            return result;
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default
        )
        {
            ThrowForReceiptInsert(command);
            return ValueTask.FromResult(result);
        }

        public override InterceptionResult<int> NonQueryExecuting(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result
        )
        {
            ThrowForReceiptInsert(command);
            return result;
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            ThrowForReceiptInsert(command);
            return ValueTask.FromResult(result);
        }

        private static void ThrowForReceiptInsert(DbCommand command)
        {
            if (
                command
                    .CommandText.TrimStart()
                    .StartsWith("INSERT", StringComparison.OrdinalIgnoreCase)
                && command.CommandText.Contains(
                    "contact_point_create_receipts",
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                throw new DbUpdateException("Injected ContactPoint receipt insert failure.");
            }
        }
    }

    private sealed class UnrelatedConcurrencyInterceptor : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        ) =>
            ValueTask.FromException<InterceptionResult<int>>(
                new DbUpdateConcurrencyException("Injected non-quota concurrency failure.")
            );
    }
}
