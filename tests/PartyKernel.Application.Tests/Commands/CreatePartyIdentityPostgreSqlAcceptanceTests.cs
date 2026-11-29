using System.Data.Common;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NSubstitute;
using PartyKernel.Application.Abstractions;
using PartyKernel.Application.Commands;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Infrastructure.Persistence;
using PartyKernel.Infrastructure.Persistence.Repositories;

namespace PartyKernel.Application.Tests.Commands;

public sealed class CreatePartyIdentityPostgreSqlAcceptanceTests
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
            var personParty = await context
                .Parties.AsNoTracking()
                .SingleAsync(x => x.Id == personId);
            var person = await context
                .PartyPeople.AsNoTracking()
                .SingleAsync(x => x.PartyId == personId);
            var organizationParty = await context
                .Parties.AsNoTracking()
                .SingleAsync(x => x.Id == organizationId);
            var organization = await context
                .PartyOrganizations.AsNoTracking()
                .SingleAsync(x => x.PartyId == organizationId);

            Assert.Equal(PartyType.Person, personParty.Type);
            Assert.Equal("أحمد", personParty.DisplayName);
            Assert.Equal("أحمد", person.FullName);
            Assert.Null(person.GivenName);
            Assert.Null(person.MiddleNames);
            Assert.Null(person.FamilyName);
            Assert.Null(person.FirstName);
            Assert.Null(person.LastName);
            Assert.Equal(PartyType.Organization, organizationParty.Type);
            Assert.Equal("Northstar", organizationParty.DisplayName);
            Assert.Equal("Northstar Trading LLC", organization.LegalName);
            Assert.Equal(
                1,
                await context
                    .PartyPersonCreateReceipts.IgnoreQueryFilters()
                    .CountAsync(x => x.TenantId == tenantId)
            );
            Assert.Equal(
                1,
                await context
                    .PartyOrganizationCreateReceipts.IgnoreQueryFilters()
                    .CountAsync(x => x.TenantId == tenantId)
            );
        }
        finally
        {
            await CleanupTenantAsync(connectionString, tenantId);
        }
    }

    [PostgreSqlFact]
    public async Task Person_profile_insert_failure_rolls_back_party_and_idempotency_receipt()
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
                    .Parties.IgnoreQueryFilters()
                    .CountAsync(x => x.TenantId == tenantId)
            );
            Assert.Equal(
                0,
                await verification
                    .PartyPeople.IgnoreQueryFilters()
                    .CountAsync(x => x.TenantId == tenantId)
            );
            Assert.Equal(
                0,
                await verification
                    .PartyPersonCreateReceipts.IgnoreQueryFilters()
                    .CountAsync(x => x.TenantId == tenantId)
            );
            var usage = await verification
                .PartyTenantUsages.IgnoreQueryFilters()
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
        PostgreSqlPartyKernelDbContext context,
        Guid tenantId
    )
    {
        var currentUser = CreateCurrentUser(tenantId);
        var unitOfWork = new PartyKernelUnitOfWork(context);
        return new CreatePersonCommandHandler(
            new PartyRepository(context),
            new PartyPersonRepository(context),
            new PartyPersonCreateReceiptRepository(context),
            new PartyTenantUsageStore(context, currentUser, unitOfWork),
            unitOfWork,
            currentUser,
            UnlimitedPartyFeature(tenantId),
            Substitute.For<ILocalizer>()
        );
    }

    private static CreateOrganizationCommandHandler CreateOrganizationHandler(
        PostgreSqlPartyKernelDbContext context,
        Guid tenantId
    )
    {
        var currentUser = CreateCurrentUser(tenantId);
        var unitOfWork = new PartyKernelUnitOfWork(context);
        return new CreateOrganizationCommandHandler(
            new PartyRepository(context),
            new PartyOrganizationRepository(context),
            new PartyOrganizationCreateReceiptRepository(context),
            new PartyTenantUsageStore(context, currentUser, unitOfWork),
            unitOfWork,
            currentUser,
            UnlimitedPartyFeature(tenantId)
        );
    }

    private static IFeatureChecker UnlimitedPartyFeature(Guid tenantId)
    {
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .GetLimitAsync(
                tenantId,
                "PartyKernel.Parties.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(-1);
        return featureChecker;
    }

    private static PostgreSqlPartyKernelDbContext CreateContext(
        string connectionString,
        Guid tenantId,
        IInterceptor? interceptor = null
    )
    {
        var builder = new DbContextOptionsBuilder<PostgreSqlPartyKernelDbContext>().UseNpgsql(
            connectionString
        );
        if (interceptor is not null)
        {
            builder.AddInterceptors(interceptor);
        }

        return new PostgreSqlPartyKernelDbContext(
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
            .PartyPersonCreateReceipts.IgnoreQueryFilters()
            .Where(x => x.TenantId == tenantId)
            .ExecuteDeleteAsync();
        await context
            .PartyOrganizationCreateReceipts.IgnoreQueryFilters()
            .Where(x => x.TenantId == tenantId)
            .ExecuteDeleteAsync();
        await context
            .PartyPeople.IgnoreQueryFilters()
            .Where(x => x.TenantId == tenantId)
            .ExecuteDeleteAsync();
        await context
            .PartyOrganizations.IgnoreQueryFilters()
            .Where(x => x.TenantId == tenantId)
            .ExecuteDeleteAsync();
        await context
            .Parties.IgnoreQueryFilters()
            .Where(x => x.TenantId == tenantId)
            .ExecuteDeleteAsync();
        await context
            .PartyTenantUsages.IgnoreQueryFilters()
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
                command.CommandText.Contains("party_people", StringComparison.OrdinalIgnoreCase)
                || command.CommandText.Contains("PartyPeople", StringComparison.OrdinalIgnoreCase)
            )
            {
                throw new InvalidOperationException(
                    "Injected Person insert failure for transaction acceptance test."
                );
            }
        }
    }
}
