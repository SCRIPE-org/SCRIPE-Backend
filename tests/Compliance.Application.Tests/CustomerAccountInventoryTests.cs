using Compliance.Infrastructure.Persistence;
using Compliance.Infrastructure.Persistence.Seeding;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Compliance.Application.Tests;

public sealed class CustomerAccountInventoryTests
{
    [Fact]
    public async Task FreshInventoryPreservesFourIdentityFieldPoliciesAndDoesNotReseed()
    {
        var options = new DbContextOptionsBuilder<PostgreSqlComplianceDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        await using var db = new PostgreSqlComplianceDbContext(options, new DatabaseOptions());
        await DataInventorySeeder.EnsureAsync(db, NullLogger.Instance, default);
        await DataInventorySeeder.EnsureAsync(db, NullLogger.Instance, default);

        var rows = await db.DataInventoryItems.IgnoreQueryFilters().AsNoTracking().ToListAsync();
        var identity = rows.Where(row => row.ModuleName == "Identity")
            .ToDictionary(row => row.FieldName);
        Assert.Equal(4, identity.Count);
        Assert.Single(rows, row => row.ModuleName == "Billing" && row.EntityName == "Invoice");

        Check("Email", "Contact", "Contract", true);
        Check("FullName", "Profile", "Contract", true);
        Check("PasswordHash", "Security", "LegalObligation", false);
        Check("PhoneNumber", "Contact", "Consent", true);

        void Check(string field, string category, string basis, bool allow)
        {
            var row = identity[field];
            Assert.Equal("CustomerAccount", row.EntityName);
            Assert.Null(row.TenantId);
            Assert.Equal(category, row.DataCategory);
            Assert.Equal(basis, row.LegalBasis);
            Assert.Equal(allow, row.IsIncludedInExport);
            Assert.Equal(allow, row.IsAnonymizedOnErasure);
        }
    }
}
