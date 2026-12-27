using System.Data.Common;
using AstraFlow.Assertions;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Domain.Interfaces;
using Contacts.Infrastructure.Persistence;
using Contacts.Infrastructure.Persistence.Repositories;
using Contacts.Infrastructure.Services;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Core.Infrastructure.Database;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NSubstitute;
using Xunit;

namespace Contacts.Application.Tests.Services;

public sealed class ContactReaderTests
{
    private readonly IContactRepository _repository = Substitute.For<IContactRepository>();
    private readonly ContactReader _reader;

    public ContactReaderTests()
    {
        _reader = new ContactReader(_repository);
    }

    [Fact]
    public async Task GetByIdAsync_MatchingTenant_ReturnsSummary()
    {
        var tenantId = Guid.NewGuid();
        var contact = new Contact
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            DisplayName = "Acme FC",
        };
        _repository.GetByIdAsync(contact.Id, Arg.Any<CancellationToken>()).Returns(contact);

        var result = await _reader.GetByIdAsync(tenantId, contact.Id, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ContactId.Should().Be(contact.Id);
        result.Value.TenantId.Should().Be(tenantId);
        result.Value.DisplayName.Should().Be("Acme FC");
    }

    [Fact]
    public async Task GetByIdAsync_NonExistentContact_ReturnsNotFound()
    {
        var tenantId = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        _repository.GetByIdAsync(contactId, Arg.Any<CancellationToken>()).Returns((Contact?)null);

        var result = await _reader.GetByIdAsync(tenantId, contactId, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task GetByIdAsync_ContactBelongsToAnotherTenant_ReturnsTheIdenticalNotFoundOutcomeAsAbsent()
    {
        var callerTenantId = Guid.NewGuid();
        var foreignTenantId = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        var foreignContact = new Contact
        {
            Id = contactId,
            TenantId = foreignTenantId,
            DisplayName = "Someone Else's Contact",
        };
        _repository.GetByIdAsync(contactId, Arg.Any<CancellationToken>()).Returns(foreignContact);
        _repository.GetByIdAsync(Guid.Empty, Arg.Any<CancellationToken>()).Returns((Contact?)null);

        var foreignResult = await _reader.GetByIdAsync(
            callerTenantId,
            contactId,
            CancellationToken.None
        );
        var absentResult = await _reader.GetByIdAsync(
            callerTenantId,
            Guid.Empty,
            CancellationToken.None
        );

        foreignResult.IsSuccess.Should().BeFalse();
        foreignResult
            .Error.Should()
            .Be(
                absentResult.Error,
                "a foreign contact and a non-existent contact must be enumeration-safe: identical to the caller"
            );
    }

    [Fact]
    public async Task GetDisplayNamesByIdsAsync_EmptyOrInvalidInputs_ShortCircuitsWithoutQueryingRepository()
    {
        var tenantId = Guid.NewGuid();

        var emptyResult = await _reader.GetDisplayNamesByIdsAsync(
            tenantId,
            Array.Empty<Guid>(),
            CancellationToken.None
        );
        var emptyGuidsResult = await _reader.GetDisplayNamesByIdsAsync(
            tenantId,
            [Guid.Empty, Guid.Empty],
            CancellationToken.None
        );
        var emptyTenantResult = await _reader.GetDisplayNamesByIdsAsync(
            Guid.Empty,
            [Guid.NewGuid()],
            CancellationToken.None
        );

        emptyResult.Should().BeEmpty();
        emptyGuidsResult.Should().BeEmpty();
        emptyTenantResult.Should().BeEmpty();
        _repository.DidNotReceive().AsNoTracking();
    }

    [Fact]
    public async Task GetDisplayNamesByIdsAsync_RelationalBatch_EnforcesTenantIsolationSoftDeleteAndSingleQuery()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var contactA1 = new Contact
        {
            Id = Guid.NewGuid(),
            TenantId = tenantA,
            Type = ContactType.Organization,
            DisplayName = "Al-Ahly Sporting Club",
        };
        var contactA2 = new Contact
        {
            Id = Guid.NewGuid(),
            TenantId = tenantA,
            Type = ContactType.Person,
            DisplayName = "Nour El-Sherbini",
        };
        var deletedContactA = new Contact
        {
            Id = Guid.NewGuid(),
            TenantId = tenantA,
            Type = ContactType.Person,
            DisplayName = "Deleted Member",
            IsDeleted = true,
        };
        var foreignContactB = new Contact
        {
            Id = Guid.NewGuid(),
            TenantId = tenantB,
            Type = ContactType.Organization,
            DisplayName = "Foreign Tenant Club",
        };
        var missingContactId = Guid.NewGuid();

        await using var db = new ContactReaderRelationalDatabase();
        await using (var seedA = db.CreateContext(tenantA))
        {
            seedA.Contacts.AddRange(contactA1, contactA2, deletedContactA);
            await seedA.SaveChangesAsync();
        }
        await using (var seedB = db.CreateContext(tenantB))
        {
            seedB.Contacts.Add(foreignContactB);
            await seedB.SaveChangesAsync();
        }

        var counter = new QueryCountInterceptor();
        await using var readContextA = db.CreateContext(tenantA, counter);
        var readerA = new ContactReader(new ContactRepository(readContextA));

        // Duplicate IDs + Guid.Empty + soft-deleted + foreign-tenant + non-existent must all resolve in 1 query.
        var result = await readerA.GetDisplayNamesByIdsAsync(
            tenantA,
            [
                contactA1.Id,
                contactA2.Id,
                contactA1.Id,
                Guid.Empty,
                deletedContactA.Id,
                foreignContactB.Id,
                missingContactId,
            ],
            CancellationToken.None
        );

        counter.ExecutedReaderCount.Should().Be(1);
        readContextA.ChangeTracker.Entries<Contact>().Should().BeEmpty();
        result.Should().HaveCount(2);
        result[contactA1.Id].Should().Be("Al-Ahly Sporting Club");
        result[contactA2.Id].Should().Be("Nour El-Sherbini");
        result.ContainsKey(deletedContactA.Id).Should().BeFalse();
        result.ContainsKey(foreignContactB.Id).Should().BeFalse();
        result.ContainsKey(missingContactId).Should().BeFalse();
        result.ContainsKey(Guid.Empty).Should().BeFalse();

        // Defense-in-depth: even if ambient DbContext tenant is tenantB, querying for tenantA returns empty.
        await using var readContextB = db.CreateContext(tenantB);
        var readerB = new ContactReader(new ContactRepository(readContextB));
        var crossTenantAttempt = await readerB.GetDisplayNamesByIdsAsync(
            tenantA,
            [foreignContactB.Id, contactA1.Id],
            CancellationToken.None
        );
        crossTenantAttempt.Should().BeEmpty();
    }

    [Fact]
    public async Task GetDisplayNamesByIdsAsync_Over1000Ids_ChunksInto500ItemSqlQueriesForOracle()
    {
        var tenantId = Guid.NewGuid();
        var ids = Enumerable.Range(0, 1050).Select(_ => Guid.NewGuid()).ToList();

        await using var db = new ContactReaderRelationalDatabase();
        await using (var seed = db.CreateContext(tenantId))
        {
            seed.Contacts.AddRange(
                new Contact
                {
                    Id = ids[0],
                    TenantId = tenantId,
                    Type = ContactType.Organization,
                    DisplayName = "First Chunk Club",
                },
                new Contact
                {
                    Id = ids[1049],
                    TenantId = tenantId,
                    Type = ContactType.Person,
                    DisplayName = "Third Chunk Member",
                }
            );
            await seed.SaveChangesAsync();
        }

        var counter = new QueryCountInterceptor();
        await using var readContext = db.CreateContext(tenantId, counter);
        var reader = new ContactReader(new ContactRepository(readContext));

        var resolved = await reader.GetDisplayNamesByIdsAsync(
            tenantId,
            ids,
            CancellationToken.None
        );

        counter.ExecutedReaderCount.Should().Be(3);
        resolved.Should().HaveCount(2);
        resolved[ids[0]].Should().Be("First Chunk Club");
        resolved[ids[1049]].Should().Be("Third Chunk Member");
    }

    private sealed class QueryCountInterceptor : DbCommandInterceptor
    {
        public int ExecutedReaderCount { get; private set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default
        )
        {
            ExecutedReaderCount++;
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    private sealed class ContactReaderRelationalDatabase : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly string _connectionString;

        public ContactReaderRelationalDatabase()
        {
            _connectionString =
                $"Data Source=file:contact-reader-{Guid.NewGuid():N}?mode=memory&cache=shared";
            _connection = new SqliteConnection(_connectionString);
            _connection.Open();
            using var context = CreateContext(Guid.Empty);
            context.Database.EnsureCreated();
        }

        public ContactsDbContext CreateContext(Guid tenantId, params IInterceptor[] interceptors)
        {
            var builder = new DbContextOptionsBuilder<SqliteContactsDbContext>().UseSqlite(
                _connectionString
            );
            if (interceptors.Length > 0)
            {
                builder.AddInterceptors(interceptors);
            }

            var currentUser = Substitute.For<ICurrentUser>();
            currentUser.TenantId.Returns(tenantId);
            currentUser.EffectiveTenantId.Returns(tenantId);
            return new SqliteContactsDbContext(
                builder.Options,
                new DatabaseOptions { Provider = "PostgreSql" },
                currentUser
            );
        }

        public ValueTask DisposeAsync() => _connection.DisposeAsync();
    }

    private sealed class SqliteContactsDbContext(
        DbContextOptions<SqliteContactsDbContext> options,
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
}
