using PartyKernel.Infrastructure.Migrations.PostgreSql;
using Microsoft.EntityFrameworkCore.Migrations.Operations;

namespace PartyKernel.Application.Tests.Persistence;

/// <summary>Verifies that the optional customer link moves without rewriting party data.</summary>
public sealed class CustomerAccountLinkMigrationTests
{
    [Theory]
    [InlineData(false, "linked_user_id", "linked_customer_account_id")]
    [InlineData(true, "linked_customer_account_id", "linked_user_id")]
    public void RenamesOnlyCustomerLink(bool reverse, string from, string to)
    {
        var migration = new PreservePartyCustomerAccountLink
        {
            ActiveProvider = "Npgsql.EntityFrameworkCore.PostgreSQL",
        };
        var operations = reverse ? migration.DownOperations : migration.UpOperations;
        var rename = Assert.IsType<RenameColumnOperation>(Assert.Single(operations));
        Assert.Equal("partykernel", rename.Schema);
        Assert.Equal("parties", rename.Table);
        Assert.Equal(from, rename.Name);
        Assert.Equal(to, rename.NewName);
    }
}
