using Xunit;

namespace CRM.Application.Tests;

public sealed class CrmPostgreSqlTargetTests
{
    private const string Database = "scripe_crm_test_1234567890abcdef1234567890abcdef";
    private const string Local = "Host=127.0.0.1;Port=55432;Username=crm_test;";

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(Local + "Database=" + Database + ";Options=-c search_path=public")]
    [InlineData(Local + "Database=" + Database + ";Search Path=public,pg_catalog")]
    [InlineData(Local + "Database=postgres")]
    [InlineData(Local + "Database=scripe_crm_test_00000000000000000000000000000000")]
    [InlineData(Local + "Database=scripe_crm_test_shared")]
    [InlineData(Local + "Database=" + Database + "_other")]
    [InlineData("Host=127.0.0.1;Username=crm_test;Database=" + Database)]
    [InlineData("Host=127.0.0.1;Port=55432;Username=postgres;Database=" + Database)]
    [InlineData("Host=127.0.0.1;Port=55432;Database=" + Database)]
    [InlineData("Host=example.test;Port=55432;Username=crm_test;Database=" + Database)]
    [InlineData("Host=127.0.0.1,example.test;Port=55432;Username=crm_test;Database=" + Database)]
    public void RefusesUnidentifiedOrSharedTargets(string? target)
    {
        Assert.Throws<InvalidOperationException>(() =>
            CrmPostgreSqlFactAttribute.RequireTestDatabase(target, null)
        );
    }

    [Fact]
    public void RefusesInheritedStartupOptionsBeforeOpeningAConnection()
    {
        Assert.Throws<InvalidOperationException>(() =>
            CrmPostgreSqlFactAttribute.RequireTestDatabase(
                Local + "Database=" + Database,
                "-c default_transaction_read_only=on"
            )
        );
    }

    [Fact]
    public void AcceptsExplicitLocalScratchDatabaseWithoutConnecting()
    {
        var target = CrmPostgreSqlFactAttribute.RequireTestDatabase(
            Local + "Database=" + Database,
            null
        );
        Assert.Equal(Database, new Npgsql.NpgsqlConnectionStringBuilder(target).Database);
    }
}
