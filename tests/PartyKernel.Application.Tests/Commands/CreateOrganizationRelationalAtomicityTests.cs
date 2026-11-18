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
using PartyKernel.Application.Abstractions;
using PartyKernel.Application.Commands;
using PartyKernel.Application.Queries;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Infrastructure.Persistence;
using PartyKernel.Infrastructure.Persistence.Repositories;

namespace PartyKernel.Application.Tests.Commands;

/// <summary>
/// Exercises the atomic Party + Organization command against a relational database.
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
        var partyId = await SeedOrganizationAsync(database, tenantId);

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt("encrypted-party-id").Returns(partyId);
        idEncryption.Encrypt(partyId).Returns("encrypted-party-id");
        var localizer = Substitute.For<ILocalizer>();

        await using var context = database.CreateContext(tenantId);
        var handler = CreateProfileHandler(context, idEncryption, localizer, tenantId);

        var result = await handler.Handle(
            new GetPartyProfileByIdQuery(partyId),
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
        var partyId = await SeedOrganizationAsync(database, ownerTenantId);

        await using var context = database.CreateContext(foreignTenantId);
        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt("encrypted-party-id").Returns(partyId);
        var localizer = Substitute.For<ILocalizer>();
        localizer.NotFound(Arg.Any<string>()).Returns("Not found");

        var handler = CreateProfileHandler(context, idEncryption, localizer, foreignTenantId);

        var result = await handler.Handle(
            new GetPartyProfileByIdQuery(partyId),
            CancellationToken.None
        );

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.NotFound, result.Error.Code);
    }

    [Fact]
    public async Task UpdatePerson_PersistsCanonicalAndStructuredUnicodeNamesWithPartyDisplayAtomically()
    {
        var tenantId = Guid.NewGuid();
        var partyId = Guid.NewGuid();
        var personId = Guid.NewGuid();
        await using var database = new PartyKernelSqliteTestDatabase();
        await using (var seed = database.CreateContext(tenantId))
        {
            seed.Parties.Add(
                new Party
                {
                    Id = partyId,
                    TenantId = tenantId,
                    Type = PartyType.Person,
                    DisplayName = "مريم",
                }
            );
            seed.PartyPeople.Add(
                new PartyPerson
                {
                    Id = personId,
                    TenantId = tenantId,
                    PartyId = partyId,
                    FullName = "مريم",
                }
            );
            await seed.SaveChangesAsync();
        }

        await using (var updateContext = database.CreateContext(tenantId))
        {
            var currentUser = CreateCurrentUser(tenantId);
            var handler = new UpdatePersonCommandHandler(
                new PartyRepository(updateContext),
                new PartyPersonRepository(updateContext),
                new PartyKernelUnitOfWork(updateContext),
                currentUser,
                Substitute.For<ILocalizer>()
            );

            var currentVersion = await updateContext
                .Parties.AsNoTracking()
                .Where(party => party.Id == partyId)
                .Select(party => party.RowVersion)
                .SingleAsync();
            var result = await handler.Handle(
                new UpdatePersonCommand(partyId, "مريم أحمد", null, "مريم", null, "أحمد")
                {
                    RowVersion = currentVersion,
                },
                CancellationToken.None
            );

            Assert.True(result.IsSuccess);
        }

        await using var verify = database.CreateContext(tenantId);
        var persistedPerson = await verify
            .PartyPeople.AsNoTracking()
            .SingleAsync(x => x.Id == personId);
        var persistedParty = await verify.Parties.AsNoTracking().SingleAsync(x => x.Id == partyId);
        Assert.Equal("مريم أحمد", persistedPerson.FullName);
        Assert.Equal("مريم", persistedPerson.GivenName);
        Assert.Equal("أحمد", persistedPerson.FamilyName);
        Assert.Equal("مريم أحمد", persistedParty.DisplayName);
        Assert.Null(persistedPerson.FirstName);
        Assert.Null(persistedPerson.LastName);

        var ids = Substitute.For<IIdEncryptionService>();
        ids.Encrypt(partyId).Returns("canonical-person-party-id");
        var profile = await CreateProfileHandler(
                verify,
                ids,
                Substitute.For<ILocalizer>(),
                tenantId
            )
            .Handle(new GetPartyProfileByIdQuery(partyId), CancellationToken.None);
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
                "PartyKernel.Parties.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(-1);

        var handler = new CreateOrganizationCommandHandler(
            new PartyRepository(context),
            new PartyOrganizationRepository(context),
            new PartyOrganizationCreateReceiptRepository(context),
            new PartyTenantUsageStore(context, currentUser, new PartyKernelUnitOfWork(context)),
            new PartyKernelUnitOfWork(context),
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
        Assert.Equal(0, await verificationContext.Parties.IgnoreQueryFilters().CountAsync());
        Assert.Equal(
            0,
            await verificationContext.PartyOrganizations.IgnoreQueryFilters().CountAsync()
        );
        Assert.Equal(
            0,
            await verificationContext
                .PartyOrganizationCreateReceipts.IgnoreQueryFilters()
                .CountAsync()
        );
        Assert.Equal(
            0,
            (await verificationContext.PartyTenantUsages.IgnoreQueryFilters().SingleAsync()).Used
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
                "PartyKernel.Parties.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(-1);

        async Task<Guid> CreateAsync()
        {
            await using var context = database.CreateContext(tenantId);
            var currentUser = CreateCurrentUser(tenantId);
            var unitOfWork = new PartyKernelUnitOfWork(context);
            var handler = new CreateOrganizationCommandHandler(
                new PartyRepository(context),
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
            await verification.Parties.IgnoreQueryFilters().CountAsync(x => !x.IsDeleted)
        );
        Assert.Equal(
            1,
            await verification.PartyOrganizations.IgnoreQueryFilters().CountAsync(x => !x.IsDeleted)
        );
        Assert.Equal(
            1,
            await verification.PartyOrganizationCreateReceipts.IgnoreQueryFilters().CountAsync()
        );
        Assert.Equal(
            1,
            (await verification.PartyTenantUsages.IgnoreQueryFilters().SingleAsync()).Used
        );
    }

    [Fact]
    public async Task CreateOrganization_ConcurrentSameKeyCommitsOneRootProfileReceiptAndQuotaSlot()
    {
        var tenantId = Guid.NewGuid();
        await using var database = new PartyKernelSqliteTestDatabase();
        await using (var seed = database.CreateContext(tenantId))
        {
            seed.PartyTenantUsages.Add(PartyTenantUsage.Initialize(tenantId, 0));
            await seed.SaveChangesAsync();
        }

        var ids = Substitute.For<IIdEncryptionService>();
        ids.Encrypt(Arg.Any<Guid>()).Returns(call => $"encrypted:{call.Arg<Guid>():N}");
        var features = Substitute.For<IFeatureChecker>();
        features
            .GetLimitAsync(
                tenantId,
                "PartyKernel.Parties.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(-1);
        var saveBarrier = new CoordinatedSaves();

        async Task<Guid> CreateAsync(bool firstWriter)
        {
            await using var context = database.CreateContext(tenantId);
            var currentUser = CreateCurrentUser(tenantId);
            var unitOfWork = new CoordinatedUnitOfWork(
                new PartyKernelUnitOfWork(context),
                saveBarrier,
                firstWriter
            );
            var handler = new CreateOrganizationCommandHandler(
                new PartyRepository(context),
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
            await verification.Parties.IgnoreQueryFilters().CountAsync(x => !x.IsDeleted)
        );
        Assert.Equal(
            1,
            await verification.PartyOrganizations.IgnoreQueryFilters().CountAsync(x => !x.IsDeleted)
        );
        Assert.Equal(
            1,
            await verification.PartyOrganizationCreateReceipts.IgnoreQueryFilters().CountAsync()
        );
        Assert.Equal(
            1,
            (await verification.PartyTenantUsages.IgnoreQueryFilters().SingleAsync()).Used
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
                "PartyKernel.Parties.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(-1);
        var handler = new CreatePersonCommandHandler(
            new PartyRepository(context),
            new PartyPersonRepository(context),
            new PartyPersonCreateReceiptRepository(context),
            new PartyTenantUsageStore(context, currentUser, new PartyKernelUnitOfWork(context)),
            new PartyKernelUnitOfWork(context),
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
        Assert.Equal(0, await verificationContext.Parties.IgnoreQueryFilters().CountAsync());
        Assert.Equal(0, await verificationContext.PartyPeople.IgnoreQueryFilters().CountAsync());
        Assert.Equal(
            0,
            await verificationContext.PartyPersonCreateReceipts.IgnoreQueryFilters().CountAsync()
        );
        Assert.Equal(
            0,
            (await verificationContext.PartyTenantUsages.IgnoreQueryFilters().SingleAsync()).Used
        );
    }

    [Fact]
    public async Task CreatePartyPerson_ReturnsConflictWhenSoftDeletedSubtypeStillReservesPartyId()
    {
        var tenantId = Guid.NewGuid();
        var partyId = Guid.NewGuid();
        await using var database = new PartyKernelSqliteTestDatabase();
        await using (var seed = database.CreateContext(tenantId))
        {
            seed.Parties.Add(
                new Party
                {
                    Id = partyId,
                    TenantId = tenantId,
                    Type = PartyType.Person,
                    DisplayName = "Person with retained profile",
                }
            );
            seed.PartyPeople.Add(
                new PartyPerson
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PartyId = partyId,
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
                new PartyRepository(context),
                new PartyKernelUnitOfWork(context),
                Substitute.For<ILocalizer>(),
                currentUser
            );

            var result = await handler.Handle(
                new CreatePartyPersonCommand(partyId, "New", "Profile", null, false),
                CancellationToken.None
            );

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorCodes.AlreadyExists, result.Error.Code);
        }

        await using var verification = database.CreateContext(tenantId);
        Assert.Equal(
            1,
            await verification
                .PartyPeople.IgnoreQueryFilters()
                .CountAsync(x => x.TenantId == tenantId && x.PartyId == partyId)
        );

        var foreignTenantId = Guid.NewGuid();
        await using var foreignContext = database.CreateContext(foreignTenantId);
        Assert.False(
            await new PartyPersonRepository(foreignContext).PartyIdExistsAsync(
                partyId,
                foreignTenantId
            )
        );
    }

    [Fact]
    public async Task CreatePartyOrganization_ReturnsConflictWhenSoftDeletedSubtypeStillReservesPartyId()
    {
        var tenantId = Guid.NewGuid();
        var partyId = Guid.NewGuid();
        await using var database = new PartyKernelSqliteTestDatabase();
        await using (var seed = database.CreateContext(tenantId))
        {
            seed.Parties.Add(
                new Party
                {
                    Id = partyId,
                    TenantId = tenantId,
                    Type = PartyType.Organization,
                    DisplayName = "Organization with retained profile",
                }
            );
            seed.PartyOrganizations.Add(
                new PartyOrganization
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PartyId = partyId,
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
                new PartyRepository(context),
                new PartyKernelUnitOfWork(context),
                Substitute.For<ILocalizer>(),
                currentUser
            );

            var result = await handler.Handle(
                new CreatePartyOrganizationCommand(partyId, "New Legal Name", null),
                CancellationToken.None
            );

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorCodes.AlreadyExists, result.Error.Code);
        }

        await using var verification = database.CreateContext(tenantId);
        Assert.Equal(
            1,
            await verification
                .PartyOrganizations.IgnoreQueryFilters()
                .CountAsync(x => x.TenantId == tenantId && x.PartyId == partyId)
        );

        var foreignTenantId = Guid.NewGuid();
        await using var foreignContext = database.CreateContext(foreignTenantId);
        Assert.False(
            await new PartyOrganizationRepository(foreignContext).PartyIdExistsAsync(
                partyId,
                foreignTenantId
            )
        );
    }

    [Fact]
    public async Task CreateContactPoint_WhenReceiptInsertFails_RollsBackContactPoint()
    {
        var tenantId = Guid.NewGuid();
        var partyId = Guid.NewGuid();
        await using var database = new PartyKernelSqliteTestDatabase();
        await using (var seed = database.CreateContext(tenantId))
        {
            seed.Parties.Add(
                new Party
                {
                    Id = partyId,
                    TenantId = tenantId,
                    Type = PartyType.Person,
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
            var unitOfWork = new PartyKernelUnitOfWork(context);
            var handler = new CreateContactPointCommandHandler(
                new ContactPointRepository(context),
                new ContactPointCreateReceiptRepository(context),
                new PartyRepository(context),
                unitOfWork,
                Substitute.For<ILocalizer>(),
                currentUser
            );

            await Assert.ThrowsAsync<DbUpdateException>(() =>
                handler.Handle(
                    new CreateContactPointCommand(
                        partyId,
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
        Assert.Single(await verificationContext.Parties.IgnoreQueryFilters().ToListAsync());
    }

    [Fact]
    public async Task PersonProfile_ReturnsCanonicalAndStructuredNamesWithoutExposingSensitiveFacts()
    {
        var tenantId = Guid.NewGuid();
        await using var database = new PartyKernelSqliteTestDatabase();
        var partyId = Guid.NewGuid();
        await using (var seed = database.CreateContext(tenantId))
        {
            seed.Parties.Add(
                new Party
                {
                    Id = partyId,
                    TenantId = tenantId,
                    Type = PartyType.Person,
                    DisplayName = "Display identity",
                }
            );
            seed.PartyPeople.Add(
                new PartyPerson
                {
                    TenantId = tenantId,
                    PartyId = partyId,
                    FullName = "أحمد",
                    GivenName = "أحمد",
                    DateOfBirth = new DateTime(2000, 1, 1),
                    IsMinor = false,
                }
            );
            await seed.SaveChangesAsync();
        }

        var ids = Substitute.For<IIdEncryptionService>();
        ids.TryDecrypt("encrypted-party-id").Returns(partyId);
        ids.Encrypt(partyId).Returns("encrypted-party-id");
        await using var context = database.CreateContext(tenantId);
        var handler = CreateProfileHandler(context, ids, Substitute.For<ILocalizer>(), tenantId);

        var result = await handler.Handle(
            new GetPartyProfileByIdQuery(partyId),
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
        var partyId = Guid.NewGuid();
        await using (var seed = database.CreateContext(ownerTenantId))
        {
            seed.Parties.Add(
                new Party
                {
                    Id = partyId,
                    TenantId = ownerTenantId,
                    Type = PartyType.Person,
                    DisplayName = "Private Identity",
                }
            );
            seed.PartyPeople.Add(
                new PartyPerson
                {
                    TenantId = ownerTenantId,
                    PartyId = partyId,
                    FullName = "Private Identity",
                }
            );
            await seed.SaveChangesAsync();
        }

        var ids = Substitute.For<IIdEncryptionService>();
        ids.TryDecrypt("foreign-id").Returns(partyId);
        var localizer = Substitute.For<ILocalizer>();
        localizer.NotFound(Arg.Any<string>()).Returns("Not found");
        await using var context = database.CreateContext(foreignTenantId);
        var handler = CreateProfileHandler(context, ids, localizer, foreignTenantId);

        var result = await handler.Handle(
            new GetPartyProfileByIdQuery(partyId),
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
        var partyId = Guid.NewGuid();
        var personId = Guid.NewGuid();
        await using var database = new PartyKernelSqliteTestDatabase();
        await using (var seed = database.CreateContext(ownerTenantId))
        {
            seed.Parties.Add(
                new Party
                {
                    Id = partyId,
                    TenantId = ownerTenantId,
                    Type = PartyType.Person,
                    DisplayName = "Private Identity",
                }
            );
            seed.PartyPeople.Add(
                new PartyPerson
                {
                    Id = personId,
                    TenantId = ownerTenantId,
                    PartyId = partyId,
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
                "PartyKernel.Parties.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(-1);

        async Task<Guid> CreateAsync()
        {
            await using var context = database.CreateContext(tenantId);
            var currentUser = Substitute.For<ICurrentUser>();
            currentUser.TenantId.Returns(tenantId);
            var handler = new CreatePersonCommandHandler(
                new PartyRepository(context),
                new PartyPersonRepository(context),
                new PartyPersonCreateReceiptRepository(context),
                new PartyTenantUsageStore(context, currentUser, new PartyKernelUnitOfWork(context)),
                new PartyKernelUnitOfWork(context),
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
        Assert.Equal(1, await verificationContext.Parties.IgnoreQueryFilters().CountAsync());
        Assert.Equal(1, await verificationContext.PartyPeople.IgnoreQueryFilters().CountAsync());
        Assert.Equal(
            1,
            await verificationContext.PartyPersonCreateReceipts.IgnoreQueryFilters().CountAsync()
        );
        Assert.Equal(
            1,
            (await verificationContext.PartyTenantUsages.IgnoreQueryFilters().SingleAsync()).Used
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
                "PartyKernel.Parties.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(-1);

        async Task<Guid> CreateAsync(string key)
        {
            await using var context = database.CreateContext(tenantId);
            var currentUser = CreateCurrentUser(tenantId);
            var unitOfWork = new PartyKernelUnitOfWork(context);
            var handler = new CreatePersonCommandHandler(
                new PartyRepository(context),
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
        Assert.Equal(2, await verificationContext.Parties.IgnoreQueryFilters().CountAsync());
        Assert.Equal(2, await verificationContext.PartyPeople.IgnoreQueryFilters().CountAsync());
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
                "PartyKernel.Parties.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(-1);

        async Task<Result<Guid>> CreateAsync(string fullName)
        {
            await using var context = database.CreateContext(tenantId);
            var currentUser = CreateCurrentUser(tenantId);
            var unitOfWork = new PartyKernelUnitOfWork(context);
            var handler = new CreatePersonCommandHandler(
                new PartyRepository(context),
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
        Assert.Equal(1, await verificationContext.Parties.IgnoreQueryFilters().CountAsync());
        Assert.Equal(1, await verificationContext.PartyPeople.IgnoreQueryFilters().CountAsync());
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
            new PartyKernelUnitOfWork(firstContext)
        );
        var secondStore = new PartyTenantUsageStore(
            secondContext,
            secondUser,
            new PartyKernelUnitOfWork(secondContext)
        );

        Assert.True(await firstStore.TryReserveAsync(tenantId, 1));
        Assert.True(await secondStore.TryReserveAsync(tenantId, 1));

        AddPerson(firstContext, tenantId, "First Person");
        AddPerson(secondContext, tenantId, "Second Person");
        Assert.Equal(
            PartyCreateSaveOutcome.Saved,
            await new PartyKernelUnitOfWork(firstContext).SavePartyCreateChangesAsync()
        );

        Assert.Equal(
            PartyCreateSaveOutcome.QuotaChangedConcurrently,
            await new PartyKernelUnitOfWork(secondContext).SavePartyCreateChangesAsync()
        );

        await using var verificationContext = database.CreateContext(tenantId);
        Assert.Equal(
            1,
            await verificationContext.Parties.IgnoreQueryFilters().CountAsync(x => !x.IsDeleted)
        );
        Assert.Equal(1, await verificationContext.PartyPeople.IgnoreQueryFilters().CountAsync());
        Assert.Equal(
            1,
            (await verificationContext.PartyTenantUsages.IgnoreQueryFilters().SingleAsync()).Used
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
        context.Parties.Add(
            new Party
            {
                TenantId = tenantId,
                Type = PartyType.Person,
                DisplayName = "Concurrency fixture",
            }
        );

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() =>
            new PartyKernelUnitOfWork(context).SavePartyCreateChangesAsync()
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
                "PartyKernel.Parties.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(1);
        var unitOfWork = new PartyKernelUnitOfWork(context);
        var handler = new CreatePersonCommandHandler(
            new PartyRepository(context),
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
        Assert.Equal(1, await context.Parties.IgnoreQueryFilters().CountAsync(x => !x.IsDeleted));
        Assert.Equal(1, (await context.PartyTenantUsages.IgnoreQueryFilters().SingleAsync()).Used);
    }

    [Theory]
    [InlineData(PartyType.Person)]
    [InlineData(PartyType.Organization)]
    public async Task SoftDeletedParty_HidesActiveSubtypeFromIdListAndProfileLookups(PartyType type)
    {
        var tenantId = Guid.NewGuid();
        await using var database = new PartyKernelSqliteTestDatabase();
        var partyId = Guid.NewGuid();
        var childId = Guid.NewGuid();
        await using (var seed = database.CreateContext(tenantId))
        {
            seed.Parties.Add(
                new Party
                {
                    Id = partyId,
                    TenantId = tenantId,
                    Type = type,
                    DisplayName = "Archived identity",
                    IsDeleted = true,
                }
            );
            if (type == PartyType.Person)
            {
                seed.PartyPeople.Add(
                    new PartyPerson
                    {
                        Id = childId,
                        TenantId = tenantId,
                        PartyId = partyId,
                        FullName = "Hidden person",
                    }
                );
            }
            else
            {
                seed.PartyOrganizations.Add(
                    new PartyOrganization
                    {
                        Id = childId,
                        TenantId = tenantId,
                        PartyId = partyId,
                        LegalName = "Hidden org",
                    }
                );
            }

            await seed.SaveChangesAsync();
        }

        await using (var context = database.CreateContext(tenantId))
        {
            if (type == PartyType.Person)
            {
                var repository = new PartyPersonRepository(context);
                Assert.Null(await repository.GetByIdAsync(childId));
                Assert.Null(await repository.GetByPartyIdAsync(partyId));
                Assert.Empty((await repository.GetPagedAsync(1, 20)).Items);
            }
            else
            {
                var repository = new PartyOrganizationRepository(context);
                Assert.Null(await repository.GetByIdAsync(childId));
                Assert.Null(await repository.GetByPartyIdAsync(partyId));
                Assert.Empty((await repository.GetPagedAsync(1, 20)).Items);
            }

            Assert.True(
                await context
                    .Parties.IgnoreQueryFilters()
                    .AnyAsync(party => party.Id == partyId && party.IsDeleted)
            );
        }

        await using (var restoredContext = database.CreateContext(tenantId))
        {
            var root = await restoredContext
                .Parties.IgnoreQueryFilters()
                .SingleAsync(party => party.Id == partyId);
            root.IsDeleted = false;
            await restoredContext.SaveChangesAsync();
        }

        await using var afterRestore = database.CreateContext(tenantId);
        Assert.Equal(
            1,
            type == PartyType.Person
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
            seed.PartyTenantUsages.Add(PartyTenantUsage.Initialize(tenantId, 0));
            await seed.SaveChangesAsync();
        }

        var ids = Substitute.For<IIdEncryptionService>();
        ids.Encrypt(Arg.Any<Guid>()).Returns(call => $"encrypted:{call.Arg<Guid>():N}");
        var features = Substitute.For<IFeatureChecker>();
        features
            .GetLimitAsync(
                tenantId,
                "PartyKernel.Parties.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(-1);
        var saveBarrier = new CoordinatedSaves();

        async Task<Guid> CreateAsync(bool firstWriter)
        {
            await using var context = database.CreateContext(tenantId);
            var currentUser = CreateCurrentUser(tenantId);
            var unitOfWork = new CoordinatedUnitOfWork(
                new PartyKernelUnitOfWork(context),
                saveBarrier,
                firstWriter
            );
            var handler = new CreatePersonCommandHandler(
                new PartyRepository(context),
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
            await verification.Parties.IgnoreQueryFilters().CountAsync(x => !x.IsDeleted)
        );
        Assert.Equal(1, await verification.PartyPeople.IgnoreQueryFilters().CountAsync());
        Assert.Equal(
            1,
            await verification.PartyPersonCreateReceipts.IgnoreQueryFilters().CountAsync()
        );
        Assert.Equal(
            1,
            (await verification.PartyTenantUsages.IgnoreQueryFilters().SingleAsync()).Used
        );
    }

    [Fact]
    public async Task PartyQuota_InitializesFromExistingActivePartyRows()
    {
        var tenantId = Guid.NewGuid();
        await using var database = new PartyKernelSqliteTestDatabase();
        await using (var seed = database.CreateContext(tenantId))
        {
            seed.Parties.Add(
                new Party
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    Type = PartyType.Organization,
                    DisplayName = "Existing Party",
                }
            );
            await seed.SaveChangesAsync();
        }

        await using var context = database.CreateContext(tenantId);
        var store = new PartyTenantUsageStore(
            context,
            CreateCurrentUser(tenantId),
            new PartyKernelUnitOfWork(context)
        );

        Assert.False(await store.TryReserveAsync(tenantId, 1));
        Assert.Equal(1, (await context.PartyTenantUsages.IgnoreQueryFilters().SingleAsync()).Used);
        Assert.Equal(1, await context.Parties.IgnoreQueryFilters().CountAsync(x => !x.IsDeleted));
    }

    [Fact]
    public async Task PartySoftDelete_ReleasesTenantQuotaInSameSave()
    {
        var tenantId = Guid.NewGuid();
        await using var database = new PartyKernelSqliteTestDatabase();
        var partyId = Guid.NewGuid();
        await using (var seed = database.CreateContext(tenantId))
        {
            seed.Parties.Add(
                new Party
                {
                    Id = partyId,
                    TenantId = tenantId,
                    Type = PartyType.Organization,
                    DisplayName = "Party to delete",
                }
            );
            seed.PartyTenantUsages.Add(PartyTenantUsage.Initialize(tenantId, 1));
            await seed.SaveChangesAsync();
        }

        await using (var context = database.CreateContext(tenantId))
        {
            var ids = Substitute.For<IIdEncryptionService>();
            ids.TryDecrypt("party-id").Returns(partyId);
            var handler = new DeletePartyCommandHandler(
                new PartyRepository(context),
                new PartyKernelUnitOfWork(context),
                Substitute.For<ILocalizer>(),
                new PartyTenantUsageStore(
                    context,
                    CreateCurrentUser(tenantId),
                    new PartyKernelUnitOfWork(context)
                ),
                CreateCurrentUser(tenantId)
            );

            var result = await handler.Handle(
                new DeletePartyCommand(partyId),
                CancellationToken.None
            );
            Assert.True(result.IsSuccess);
        }

        await using var verificationContext = database.CreateContext(tenantId);
        Assert.Equal(
            0,
            (await verificationContext.PartyTenantUsages.IgnoreQueryFilters().SingleAsync()).Used
        );
        Assert.True(
            (await verificationContext.Parties.IgnoreQueryFilters().SingleAsync()).IsDeleted
        );
    }

    [Fact]
    public async Task PersonRootDelete_HidesSubtypeAndRepeatedDeleteDoesNotReleaseQuotaAgain()
    {
        var tenantId = Guid.NewGuid();
        var partyId = Guid.NewGuid();
        var personId = Guid.NewGuid();
        await using var database = new PartyKernelSqliteTestDatabase();
        await using (var seed = database.CreateContext(tenantId))
        {
            seed.Parties.Add(
                new Party
                {
                    Id = partyId,
                    TenantId = tenantId,
                    Type = PartyType.Person,
                    DisplayName = "Mariam",
                }
            );
            seed.PartyPeople.Add(
                new PartyPerson
                {
                    Id = personId,
                    TenantId = tenantId,
                    PartyId = partyId,
                    FullName = "مريم",
                }
            );
            seed.PartyTenantUsages.Add(PartyTenantUsage.Initialize(tenantId, 1));
            await seed.SaveChangesAsync();
        }

        var ids = Substitute.For<IIdEncryptionService>();
        ids.TryDecrypt("party-id").Returns(partyId);
        async Task<Core.Application.Common.Result> DeleteAsync()
        {
            await using var context = database.CreateContext(tenantId);
            var currentUser = CreateCurrentUser(tenantId);
            var unitOfWork = new PartyKernelUnitOfWork(context);
            var handler = new DeletePartyCommandHandler(
                new PartyRepository(context),
                unitOfWork,
                Substitute.For<ILocalizer>(),
                new PartyTenantUsageStore(context, currentUser, unitOfWork),
                currentUser
            );
            return await handler.Handle(new DeletePartyCommand(partyId), CancellationToken.None);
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
                .Parties.IgnoreQueryFilters()
                .AnyAsync(party => party.Id == partyId && party.IsDeleted)
        );
        Assert.True(
            await verification
                .PartyPeople.IgnoreQueryFilters()
                .AnyAsync(person => person.Id == personId && !person.IsDeleted)
        );
        Assert.Equal(
            0,
            (await verification.PartyTenantUsages.IgnoreQueryFilters().SingleAsync()).Used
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
            seed.Parties.AddRange(
                new Party
                {
                    Id = firstPartyId,
                    TenantId = tenantId,
                    Type = PartyType.Person,
                    DisplayName = "Same Name",
                },
                new Party
                {
                    Id = secondPartyId,
                    TenantId = tenantId,
                    Type = PartyType.Person,
                    DisplayName = "Same Name",
                }
            );
            await seed.SaveChangesAsync();
        }

        await using (var firstWrite = database.CreateContext(tenantId))
        {
            firstWrite.PartyPersonCreateReceipts.Add(
                new PartyPersonCreateReceipt
                {
                    TenantId = tenantId,
                    KeyHash = "same-key-hash",
                    RequestHash = "payload-one",
                    PartyId = firstPartyId,
                }
            );
            await firstWrite.SaveChangesAsync();
        }

        await using (var duplicateWrite = database.CreateContext(tenantId))
        {
            duplicateWrite.PartyPersonCreateReceipts.Add(
                new PartyPersonCreateReceipt
                {
                    TenantId = tenantId,
                    KeyHash = "same-key-hash",
                    RequestHash = "payload-one",
                    PartyId = secondPartyId,
                }
            );
            await Assert.ThrowsAsync<DbUpdateException>(() => duplicateWrite.SaveChangesAsync());
        }

        await using var verify = database.CreateContext(tenantId);
        Assert.Equal(1, await verify.PartyPersonCreateReceipts.IgnoreQueryFilters().CountAsync());
        Assert.Equal(2, await verify.Parties.IgnoreQueryFilters().CountAsync());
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
                "PartyKernel.Parties.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(-1);
        var ids = Substitute.For<IIdEncryptionService>();
        ids.Encrypt(Arg.Any<Guid>()).Returns("encrypted-party-id");
        var handler = new CreatePersonCommandHandler(
            new PartyRepository(context),
            new PartyPersonRepository(context),
            new PartyPersonCreateReceiptRepository(context),
            new PartyTenantUsageStore(context, currentUser, new PartyKernelUnitOfWork(context)),
            new PartyKernelUnitOfWork(context),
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
            .PartyPeople.IgnoreQueryFilters()
            .SingleAsync(x => x.FullName == fullName);
        var party = await context
            .Parties.IgnoreQueryFilters()
            .SingleAsync(x => x.Id == person.PartyId);
        Assert.Equal(fullName, person.FullName);
        Assert.Equal(fullName, party.DisplayName);
        Assert.Null(person.FirstName);
        Assert.Null(person.LastName);
        Assert.Null(person.FamilyName);
    }

    private static GetPartyProfileByIdQueryHandler CreateProfileHandler(
        PartyKernelDbContext context,
        IIdEncryptionService ids,
        ILocalizer localizer,
        Guid tenantId
    )
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.HasPermissionForTenant("party-people.view", tenantId).Returns(true);
        currentUser.HasPermissionForTenant("party-organizations.view", tenantId).Returns(true);
        var restrictions = Substitute.For<IRestrictedFieldsResolver>();
        restrictions
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        return new GetPartyProfileByIdQueryHandler(
            new PartyRepository(context),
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
        var partyId = Guid.NewGuid();
        context.Parties.Add(
            new Party
            {
                Id = partyId,
                TenantId = tenantId,
                Type = PartyType.Organization,
                DisplayName = "Trading Name",
            }
        );
        context.PartyOrganizations.Add(
            new PartyOrganization
            {
                TenantId = tenantId,
                PartyId = partyId,
                LegalName = "Legal Name",
            }
        );
        await context.SaveChangesAsync();
        return partyId;
    }

    private static ICurrentUser CreateCurrentUser(Guid tenantId)
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        return currentUser;
    }

    private static void AddPerson(PartyKernelDbContext context, Guid tenantId, string fullName)
    {
        var partyId = Guid.NewGuid();
        context.Parties.Add(
            new Party
            {
                Id = partyId,
                TenantId = tenantId,
                Type = PartyType.Person,
                DisplayName = fullName,
            }
        );
        context.PartyPeople.Add(
            new PartyPerson
            {
                TenantId = tenantId,
                PartyId = partyId,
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
        IPartyKernelUnitOfWork inner,
        CoordinatedSaves coordination,
        bool firstWriter
    ) : IPartyKernelUnitOfWork
    {
        public async Task<PartyCreateSaveOutcome> SavePartyCreateChangesAsync(
            CancellationToken ct = default
        )
        {
            await coordination.WaitUntilBothReadyAsync(firstWriter, ct);
            try
            {
                return await inner.SavePartyCreateChangesAsync(ct);
            }
            finally
            {
                if (firstWriter)
                {
                    coordination.FirstWriterSaved();
                }
            }
        }

        public async Task<PartyUpdateSaveOutcome> SavePartyUpdateChangesAsync(
            CancellationToken ct = default
        )
        {
            await coordination.WaitUntilBothReadyAsync(firstWriter, ct);
            try
            {
                return await inner.SavePartyUpdateChangesAsync(ct);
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

        public PartyKernelDbContext CreateContext(Guid tenantId, IInterceptor? interceptor = null)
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
    ) : PartyKernelDbContext(options, databaseOptions, currentUser)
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
                    "PartyOrganizations",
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
                || command.CommandText.Contains("PartyPeople", StringComparison.OrdinalIgnoreCase)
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
