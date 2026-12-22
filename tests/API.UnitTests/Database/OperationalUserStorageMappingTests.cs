using Core.Infrastructure.Database;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using PartyKernel.Domain.Entities;
using PartyKernel.Infrastructure.Persistence;
using OperationalUser = Identity.Domain.Entities.User;

namespace API.UnitTests.Database;

public sealed class OperationalUserStorageMappingTests
{
    [Theory]
    [InlineData(DatabaseProvider.SqlServer, "Admins", "AdminId", "LinkedAdminId")]
    [InlineData(DatabaseProvider.Oracle, "ADMINS", "ADMIN_ID", "LINKED_ADMIN_ID")]
    [InlineData(DatabaseProvider.PostgreSql, "admins", "admin_id", "linked_admin_id")]
    public void UsesExistingTableAndColumns(
        DatabaseProvider provider,
        string adminTable,
        string adminId,
        string linkedAdminId
    )
    {
        using var identity = CreateIdentityContext(provider);
        using var partyKernel = CreatePartyKernelContext(provider);

        Assert.False(identity.Database.HasPendingModelChanges());
        Assert.False(partyKernel.Database.HasPendingModelChanges());
        var entity = identity.Model.FindEntityType(typeof(OperationalUser))!;
        Assert.Equal(adminTable, entity.GetTableName());
        AssertColumn(identity, typeof(DeviceRegistration), nameof(DeviceRegistration.UserId), adminId);
        AssertColumn(identity, typeof(ExternalLogin), nameof(ExternalLogin.UserId), adminId);
        AssertColumn(identity, typeof(OtpCode), nameof(OtpCode.UserId), adminId);
        AssertColumn(identity, typeof(RefreshToken), nameof(RefreshToken.UserId), adminId);
        AssertColumn(partyKernel, typeof(Party), nameof(Party.LinkedUserId), linkedAdminId);
    }

    private static void AssertColumn(DbContext context, Type type, string property, string expected)
    {
        var entity = context.Model.FindEntityType(type)!;
        var table = StoreObjectIdentifier.Table(entity.GetTableName()!, entity.GetSchema());
        Assert.Equal(expected, entity.FindProperty(property)!.GetColumnName(table));
    }

    private static IdentityDbContext CreateIdentityContext(DatabaseProvider provider) =>
        provider switch
        {
            DatabaseProvider.SqlServer => new SqlServerIdentityDbContext(
                new DbContextOptionsBuilder<SqlServerIdentityDbContext>().UseSqlServer().Options,
                new DatabaseOptions { Provider = provider.ToString() }
            ),
            DatabaseProvider.Oracle => new OracleIdentityDbContext(
                new DbContextOptionsBuilder<OracleIdentityDbContext>().UseOracle().Options,
                new DatabaseOptions { Provider = provider.ToString() }
            ),
            DatabaseProvider.PostgreSql => new PostgreSqlIdentityDbContext(
                new DbContextOptionsBuilder<PostgreSqlIdentityDbContext>().UseNpgsql().Options,
                new DatabaseOptions { Provider = provider.ToString() }
            ),
            _ => throw new ArgumentOutOfRangeException(nameof(provider)),
        };

    private static PartyKernelDbContext CreatePartyKernelContext(DatabaseProvider provider) =>
        provider switch
        {
            DatabaseProvider.SqlServer => new SqlServerPartyKernelDbContext(
                new DbContextOptionsBuilder<SqlServerPartyKernelDbContext>().UseSqlServer().Options,
                new DatabaseOptions { Provider = provider.ToString() }
            ),
            DatabaseProvider.Oracle => new OraclePartyKernelDbContext(
                new DbContextOptionsBuilder<OraclePartyKernelDbContext>().UseOracle().Options,
                new DatabaseOptions { Provider = provider.ToString() }
            ),
            DatabaseProvider.PostgreSql => new PostgreSqlPartyKernelDbContext(
                new DbContextOptionsBuilder<PostgreSqlPartyKernelDbContext>().UseNpgsql().Options,
                new DatabaseOptions { Provider = provider.ToString() }
            ),
            _ => throw new ArgumentOutOfRangeException(nameof(provider)),
        };
}
