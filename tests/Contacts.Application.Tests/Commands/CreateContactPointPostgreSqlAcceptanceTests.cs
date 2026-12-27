using Core.Application.Abstractions;
using Core.Application.Localization;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using NSubstitute;
using Contacts.Application.Abstractions;
using Contacts.Application.Commands;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Infrastructure.Persistence;
using Contacts.Infrastructure.Persistence.Repositories;

namespace Contacts.Application.Tests.Commands;

public sealed class CreateContactPointPostgreSqlAcceptanceTests
{
    internal const string ConnectionVariable = "SCRIPE_CONTACTS_TEST_CONNECTION";

    [PostgreSqlFact]
    public async Task Create_replays_same_key_scopes_reads_by_tenant_and_rolls_back_receipt_failure()
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionVariable)!;
        var databaseName = new NpgsqlConnectionStringBuilder(connectionString).Database;
        if (
            string.IsNullOrWhiteSpace(databaseName)
            || !databaseName.StartsWith("SCRIPE_CONTACT_E2E_", StringComparison.OrdinalIgnoreCase)
        )
        {
            throw new InvalidOperationException(
                "Contacts PostgreSQL acceptance tests must target an isolated SCRIPE_CONTACT_E2E_ database."
            );
        }

        var ownerTenantId = Guid.NewGuid();
        var rollbackTenantId = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        var rollbackContactId = Guid.NewGuid();
        var command = new CreateContactPointCommand(
            contactId,
            ContactPointType.Email,
            "contact.point.pg.acceptance@example.test",
            true,
            "contact-point-postgres-retry"
        );
        var phoneCommand = new CreateContactPointCommand(
            contactId,
            ContactPointType.Phone,
            "+1-202-555-0185",
            false,
            "contact-point-postgres-phone"
        );

        try
        {
            await using (var seed = CreateContext(connectionString, ownerTenantId))
            {
                seed.Contacts.Add(CreateContact(ownerTenantId, contactId));
                await seed.SaveChangesAsync();
            }

            // Exercise the actual uniqueness race with independent DbContexts. Both requests use
            // the same tenant/key/payload; one commit wins and the other must replay that ID.
            var createResults = await Task.WhenAll(
                CreateAsync(connectionString, ownerTenantId, command),
                CreateAsync(connectionString, ownerTenantId, command)
            );
            var firstId = createResults[0];

            Assert.Equal(firstId, createResults[1]);
            Assert.NotEqual(Guid.Empty, firstId);
            var phoneId = await CreateAsync(connectionString, ownerTenantId, phoneCommand);
            Assert.NotEqual(Guid.Empty, phoneId);

            await using (var ownerRead = CreateContext(connectionString, ownerTenantId))
            {
                var repository = new ContactPointRepository(ownerRead);
                var email = await repository.GetByIdReadOnlyAsync(firstId);
                var phone = await repository.GetByIdReadOnlyAsync(phoneId);

                Assert.NotNull(email);
                Assert.Equal(contactId, email.ContactId);
                Assert.Equal(ContactPointType.Email, email.Type);
                Assert.Equal("contact.point.pg.acceptance@example.test", email.Value);
                Assert.True(email.IsPrimary);
                Assert.NotNull(phone);
                Assert.Equal(contactId, phone.ContactId);
                Assert.Equal(ContactPointType.Phone, phone.Type);
                Assert.Equal("+1-202-555-0185", phone.Value);
                Assert.False(phone.IsPrimary);
                Assert.Equal(
                    2,
                    await ownerRead
                        .ContactPoints.IgnoreQueryFilters()
                        .CountAsync(item => item.TenantId == ownerTenantId)
                );
                Assert.Equal(
                    2,
                    await ownerRead
                        .ContactPointCreateReceipts.IgnoreQueryFilters()
                        .CountAsync(receipt => receipt.TenantId == ownerTenantId)
                );
            }

            await using (var foreignRead = CreateContext(connectionString, Guid.NewGuid()))
            {
                Assert.Null(
                    await new ContactPointRepository(foreignRead).GetByIdReadOnlyAsync(firstId)
                );
                Assert.Null(
                    await new ContactPointRepository(foreignRead).GetByIdReadOnlyAsync(phoneId)
                );
            }

            await using (var seed = CreateContext(connectionString, rollbackTenantId))
            {
                seed.Contacts.Add(CreateContact(rollbackTenantId, rollbackContactId));
                await seed.SaveChangesAsync();
            }

            await using (
                var failingContext = CreateContext(
                    connectionString,
                    rollbackTenantId,
                    new FailReceiptInsertInterceptor(rollbackTenantId)
                )
            )
            {
                var handler = CreateHandler(failingContext, rollbackTenantId);
                await Assert.ThrowsAsync<DbUpdateException>(() =>
                    handler.Handle(
                        new CreateContactPointCommand(
                            rollbackContactId,
                            ContactPointType.Phone,
                            "+1-202-555-0186",
                            false,
                            "contact-point-postgres-rollback"
                        ),
                        CancellationToken.None
                    )
                );
            }

            await using var rollbackRead = CreateContext(connectionString, rollbackTenantId);
            Assert.Equal(
                0,
                await rollbackRead
                    .ContactPoints.IgnoreQueryFilters()
                    .CountAsync(item => item.TenantId == rollbackTenantId)
            );
            Assert.Equal(
                0,
                await rollbackRead
                    .ContactPointCreateReceipts.IgnoreQueryFilters()
                    .CountAsync(receipt => receipt.TenantId == rollbackTenantId)
            );
            Assert.NotNull(
                await rollbackRead
                    .Contacts.IgnoreQueryFilters()
                    .SingleOrDefaultAsync(contact => contact.Id == rollbackContactId)
            );
        }
        finally
        {
            await CleanupTenantAsync(connectionString, ownerTenantId);
            await CleanupTenantAsync(connectionString, rollbackTenantId);
        }
    }

    private static async Task<Guid> CreateAsync(
        string connectionString,
        Guid tenantId,
        CreateContactPointCommand command
    )
    {
        await using var context = CreateContext(connectionString, tenantId);
        var result = await CreateHandler(context, tenantId).Handle(command, CancellationToken.None);
        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Message : null);
        return result.Value;
    }

    private static CreateContactPointCommandHandler CreateHandler(
        PostgreSqlContactsDbContext context,
        Guid tenantId
    )
    {
        var currentUser = CreateCurrentUser(tenantId);
        var unitOfWork = new ContactsUnitOfWork(context);
        return new CreateContactPointCommandHandler(
            new ContactPointRepository(context),
            new ContactPointCreateReceiptRepository(context),
            new ContactRepository(context),
            unitOfWork,
            Substitute.For<ILocalizer>(),
            currentUser
        );
    }

    private static PostgreSqlContactsDbContext CreateContext(
        string connectionString,
        Guid tenantId,
        IInterceptor? interceptor = null
    )
    {
        var optionsBuilder =
            new DbContextOptionsBuilder<PostgreSqlContactsDbContext>().UseNpgsql(
                connectionString
            );
        if (interceptor is not null)
        {
            optionsBuilder.AddInterceptors(interceptor);
        }

        var options = new DatabaseOptions
        {
            Provider = "PostgreSql",
            ConnectionString = connectionString,
        };
        return new PostgreSqlContactsDbContext(
            optionsBuilder.Options,
            options,
            CreateCurrentUser(tenantId)
        );
    }

    private static ICurrentUser CreateCurrentUser(Guid tenantId)
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        return currentUser;
    }

    private static Contact CreateContact(Guid tenantId, Guid contactId) =>
        new()
        {
            Id = contactId,
            TenantId = tenantId,
            Type = ContactType.Person,
            DisplayName = "ContactPoint PostgreSQL acceptance fixture",
        };

    private static async Task CleanupTenantAsync(string connectionString, Guid tenantId)
    {
        await using var context = CreateContext(connectionString, tenantId);
        await using var transaction = await context.Database.BeginTransactionAsync();
        await context
            .ContactPointCreateReceipts.IgnoreQueryFilters()
            .Where(receipt => receipt.TenantId == tenantId)
            .ExecuteDeleteAsync();
        await context
            .ContactPoints.IgnoreQueryFilters()
            .Where(item => item.TenantId == tenantId)
            .ExecuteDeleteAsync();
        await context
            .Contacts.IgnoreQueryFilters()
            .Where(contact => contact.TenantId == tenantId)
            .ExecuteDeleteAsync();
        await transaction.CommitAsync();
    }

    private sealed class FailReceiptInsertInterceptor(Guid tenantId) : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            eventData
                .Context!.Set<ContactPointCreateReceipt>()
                .Add(
                    new ContactPointCreateReceipt
                    {
                        TenantId = tenantId,
                        KeyHash = new string('F', 64),
                        RequestHash = new string('E', 64),
                        ContactPointId = Guid.NewGuid(),
                    }
                );
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }
}

public sealed class PostgreSqlFactAttribute : FactAttribute
{
    public PostgreSqlFactAttribute()
    {
        if (
            string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable(
                    CreateContactPointPostgreSqlAcceptanceTests.ConnectionVariable
                )
            )
        )
        {
            Skip =
                $"Set {CreateContactPointPostgreSqlAcceptanceTests.ConnectionVariable} to run the isolated PostgreSQL acceptance test.";
        }
    }
}
