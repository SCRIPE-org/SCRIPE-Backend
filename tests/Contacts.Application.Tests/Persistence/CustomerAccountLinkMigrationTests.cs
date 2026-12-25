using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Contacts.Infrastructure.Migrations.PostgreSql;

namespace Contacts.Application.Tests.Persistence;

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
        Assert.Equal("contacts", rename.Schema);
        Assert.Equal("contacts", rename.Table);
        Assert.Equal(from, rename.Name);
        Assert.Equal(to, rename.NewName);
    }
}
