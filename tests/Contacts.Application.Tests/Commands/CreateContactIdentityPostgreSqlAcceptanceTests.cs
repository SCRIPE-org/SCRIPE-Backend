using System.Data.Common;
using Contacts.Application.Abstractions;
using Contacts.Application.Commands;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Infrastructure.Persistence;
using Contacts.Infrastructure.Persistence.Repositories;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NSubstitute;

namespace Contacts.Application.Tests.Commands;

public sealed class CreateContactIdentityPostgreSqlAcceptanceTests
{
    [PostgreSqlFact]
    public async Task Concurrent_person_and_organization_creates_persist_canonical_profiles_and_person_names_without_splitting()
    {
        var connectionString = Environment.GetEnvironmentVariable(
            CreateContactPointPostgreSqlAcceptanceTests.ConnectionVariable
        )!;
        var tenantId = Guid.NewGuid();

        try
        {
            var personCommand = new CreatePersonCommand(
                "أحمد",
                null,
                null,
                null,
                null,
                "person-postgres-acceptance"
            );
            var personResults = await Task.WhenAll(
                CreatePersonAsync(connectionString, tenantId, personCommand),
                CreatePersonAsync(connectionString, tenantId, personCommand)
            );
            var personId = personResults[0];
            var replayedPersonId = personResults[1];
            var organizationId = await CreateOrganizationAsync(
                connectionString,
                tenantId,
                new CreateOrganizationCommand(
                    "Northstar Trading LLC",
                    "Northstar",
                    "organization-postgres-acceptance"
                )
            );

            Assert.Equal(personId, replayedPersonId);
            Assert.NotEqual(Guid.Empty, personId);
            Assert.NotEqual(Guid.Empty, organizationId);
            Assert.NotEqual(personId, organizationId);

            await using var context = CreateContext(connectionString, tenantId);
            var personContact = await context
                .Contacts.AsNoTracking()
                .SingleAsync(x => x.Id == personId);
            var person = await context
                .PersonProfiles.AsNoTracking()
                .SingleAsync(x => x.ContactId == personId);
            var organizationContact = await context
                .Contacts.AsNoTracking()
                .SingleAsync(x => x.Id == organizationId);
            var organization = await context
                .OrganizationProfiles.AsNoTracking()
                .SingleAsync(x => x.ContactId == organizationId);

            Assert.Equal(ContactType.Person, personContact.Type);
            Assert.Equal("أحمد", personContact.DisplayName);
            Assert.Equal("أحمد", person.FullName);
            Assert.Null(person.GivenName);
            Assert.Null(person.MiddleNames);
            Assert.Null(person.FamilyName);
            Assert.Null(person.FirstName);
            Assert.Null(person.LastName);
            Assert.Equal(ContactType.Organization, organizationContact.Type);
            Assert.Equal("Northstar", organizationContact.DisplayName);
            Assert.Equal("Northstar Trading LLC", organization.LegalName);
            Assert.Equal(
                1,
                await context
                    .PersonProfileCreateReceipts.IgnoreQueryFilters()
                    .CountAsync(x => x.TenantId == tenantId)
            );
            Assert.Equal(
                1,
                await context
                    .OrganizationProfileCreateReceipts.IgnoreQueryFilters()
                    .CountAsync(x => x.TenantId == tenantId)
            );
        }
        finally
        {
            await CleanupTenantAsync(connectionString, tenantId);
        }
    }

    [PostgreSqlFact]
    public async Task Person_profile_insert_failure_rolls_back_contact_and_idempotency_receipt()
    {
        var connectionString = Environment.GetEnvironmentVariable(
            CreateContactPointPostgreSqlAcceptanceTests.ConnectionVariable
        )!;
        var tenantId = Guid.NewGuid();

        try
        {
            await using (
                var context = CreateContext(
                    connectionString,
                    tenantId,
                    new FailPersonInsertInterceptor()
                )
            )
            {
                var handler = CreatePersonHandler(context, tenantId);
                await Assert.ThrowsAsync<DbUpdateException>(() =>
                    handler.Handle(
                        new CreatePersonCommand(
                            "مريم",
                            null,
                            null,
                            null,
                            null,
                            "person-postgres-rollback"
                        ),
                        CancellationToken.None
                    )
                );
            }

            await using var verification = CreateContext(connectionString, tenantId);
            Assert.Equal(
                0,
                await verification
                    .Contacts.IgnoreQueryFilters()
                    .CountAsync(x => x.TenantId == tenantId)
            );
            Assert.Equal(
                0,
                await verification
                    .PersonProfiles.IgnoreQueryFilters()
                    .CountAsync(x => x.TenantId == tenantId)
            );
            Assert.Equal(
                0,
                await verification
                    .PersonProfileCreateReceipts.IgnoreQueryFilters()
                    .CountAsync(x => x.TenantId == tenantId)
            );
            var usage = await verification
                .ContactTenantUsages.IgnoreQueryFilters()
                .SingleOrDefaultAsync(x => x.TenantId == tenantId);
            Assert.True(usage is null || usage.Used == 0);
        }
        finally
        {
            await CleanupTenantAsync(connectionString, tenantId);
        }
    }

    private static async Task<Guid> CreatePersonAsync(
        string connectionString,
        Guid tenantId,
        CreatePersonCommand command
    )
    {
        await using var context = CreateContext(connectionString, tenantId);
        var result = await CreatePersonHandler(context, tenantId)
            .Handle(command, CancellationToken.None);
        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Message : null);
        return result.Value;
    }

    private static async Task<Guid> CreateOrganizationAsync(
        string connectionString,
        Guid tenantId,
        CreateOrganizationCommand command
    )
    {
        await using var context = CreateContext(connectionString, tenantId);
        var result = await CreateOrganizationHandler(context, tenantId)
            .Handle(command, CancellationToken.None);
        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Message : null);
        return result.Value;
    }

    private static CreatePersonCommandHandler CreatePersonHandler(
        PostgreSqlContactsDbContext context,
        Guid tenantId
    )
    {
        var currentUser = CreateCurrentUser(tenantId);
        var unitOfWork = new ContactsUnitOfWork(context);
        return new CreatePersonCommandHandler(
            new ContactRepository(context),
            new PersonProfileRepository(context),
            new PersonProfileCreateReceiptRepository(context),
            new ContactTenantUsageStore(context, currentUser, unitOfWork),
            unitOfWork,
            currentUser,
            UnlimitedContactFeature(tenantId),
            Substitute.For<ILocalizer>()
        );
    }

    private static CreateOrganizationCommandHandler CreateOrganizationHandler(
        PostgreSqlContactsDbContext context,
        Guid tenantId
    )
    {
        var currentUser = CreateCurrentUser(tenantId);
        var unitOfWork = new ContactsUnitOfWork(context);
        return new CreateOrganizationCommandHandler(
            new ContactRepository(context),
            new OrganizationProfileRepository(context),
            new OrganizationProfileCreateReceiptRepository(context),
            new ContactTenantUsageStore(context, currentUser, unitOfWork),
            unitOfWork,
            currentUser,
            UnlimitedContactFeature(tenantId)
        );
    }

    private static IFeatureChecker UnlimitedContactFeature(Guid tenantId)
    {
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .GetLimitAsync(tenantId, "Contacts.Contacts.MaxPerTenant", Arg.Any<CancellationToken>())
            .Returns(-1);
        return featureChecker;
    }

    private static PostgreSqlContactsDbContext CreateContext(
        string connectionString,
        Guid tenantId,
        IInterceptor? interceptor = null
    )
    {
        var builder = new DbContextOptionsBuilder<PostgreSqlContactsDbContext>().UseNpgsql(
            connectionString
        );
        if (interceptor is not null)
        {
            builder.AddInterceptors(interceptor);
        }

        return new PostgreSqlContactsDbContext(
            builder.Options,
            new DatabaseOptions { Provider = "PostgreSql", ConnectionString = connectionString },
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

    private static async Task CleanupTenantAsync(string connectionString, Guid tenantId)
    {
        await using var context = CreateContext(connectionString, tenantId);
        await using var transaction = await context.Database.BeginTransactionAsync();
        await context
            .PersonProfileCreateReceipts.IgnoreQueryFilters()
            .Where(x => x.TenantId == tenantId)
            .ExecuteDeleteAsync();
        await context
            .OrganizationProfileCreateReceipts.IgnoreQueryFilters()
            .Where(x => x.TenantId == tenantId)
            .ExecuteDeleteAsync();
        await context
            .PersonProfiles.IgnoreQueryFilters()
            .Where(x => x.TenantId == tenantId)
            .ExecuteDeleteAsync();
        await context
            .OrganizationProfiles.IgnoreQueryFilters()
            .Where(x => x.TenantId == tenantId)
            .ExecuteDeleteAsync();
        await context
            .Contacts.IgnoreQueryFilters()
            .Where(x => x.TenantId == tenantId)
            .ExecuteDeleteAsync();
        await context
            .ContactTenantUsages.IgnoreQueryFilters()
            .Where(x => x.TenantId == tenantId)
            .ExecuteDeleteAsync();
        await transaction.CommitAsync();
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
                command.CommandText.Contains("person_profiles", StringComparison.OrdinalIgnoreCase)
                || command.CommandText.Contains(
                    "PersonProfiles",
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                throw new InvalidOperationException(
                    "Injected Person insert failure for transaction acceptance test."
                );
            }
        }
    }
}
