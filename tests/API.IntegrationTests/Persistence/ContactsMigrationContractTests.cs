using System.Text.RegularExpressions;
using AstraFlow.Assertions;
using Contacts.Infrastructure.Persistence;
using Core.Domain.Enums;
using Core.Infrastructure.Database;
using Core.Infrastructure.RowLevelSecurity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;

namespace Contacts.Infrastructure.Tests.Migrations;

/// <summary>
/// Active Contacts model checks and isolated historical upgrade contracts for the
/// 3-provider migration set (OR-A2 / D-ORA-COUNT / D-COL Option A / D-XMOD).
/// </summary>
public sealed class ContactsMigrationContractTests
{
    private static readonly string RetainedAssembly = typeof(ContactsMigrationContractTests)
        .Assembly.GetName()
        .Name!;

    private static string ReadMigration(string module, string provider, string fileName)
    {
        var path = Path.Combine(
            AppContext.BaseDirectory,
            "RetainedMigrations",
            module,
            provider,
            fileName
        );
        File.Exists(path).Should().BeTrue($"expected migration file at {path}");
        return File.ReadAllText(path);
    }

    private static DatabaseOptions CreateOptions(DatabaseProvider provider) =>
        new()
        {
            Mode = "Single",
            Provider = provider.ToString(),
            ConnectionString = provider switch
            {
                DatabaseProvider.PostgreSql =>
                    "Host=localhost;Database=contacts_contract_test;Username=u;Password=p",
                DatabaseProvider.SqlServer =>
                    "Server=localhost;Database=contacts_contract_test;Trusted_Connection=True;",
                DatabaseProvider.Oracle => "Data Source=localhost/XEPDB1;User Id=u;Password=p;",
                _ => throw new ArgumentOutOfRangeException(nameof(provider)),
            },
        };

    private static (
        IModel Model,
        IMigrationsAssembly Migrations,
        bool HasPendingModelChanges
    ) InspectProvider(DatabaseProvider provider)
    {
        using var ctx = CreateContext(provider);
        return (
            ctx.GetService<IDesignTimeModel>().Model,
            ctx.GetService<IMigrationsAssembly>(),
            ctx.Database.HasPendingModelChanges()
        );
    }

    private static DbContext CreateContext(DatabaseProvider provider, bool retained = false)
    {
        return provider switch
        {
            DatabaseProvider.PostgreSql => new PostgreSqlContactsDbContext(
                new DbContextOptionsBuilder<PostgreSqlContactsDbContext>()
                    .UseNpgsql(
                        CreateOptions(provider).ConnectionString,
                        options =>
                        {
                            if (retained)
                                options.MigrationsAssembly(RetainedAssembly);
                        }
                    )
                    .Options,
                CreateOptions(provider)
            ),
            DatabaseProvider.SqlServer => new SqlServerContactsDbContext(
                new DbContextOptionsBuilder<SqlServerContactsDbContext>()
                    .UseSqlServer(
                        CreateOptions(provider).ConnectionString,
                        options =>
                        {
                            if (retained)
                                options.MigrationsAssembly(RetainedAssembly);
                        }
                    )
                    .Options,
                CreateOptions(provider)
            ),
            DatabaseProvider.Oracle => new OracleContactsDbContext(
                new DbContextOptionsBuilder<OracleContactsDbContext>()
                    .UseOracle(
                        CreateOptions(provider).ConnectionString,
                        options =>
                        {
                            if (retained)
                                options.MigrationsAssembly(RetainedAssembly);
                        }
                    )
                    .Options,
                CreateOptions(provider)
            ),
            _ => throw new ArgumentOutOfRangeException(nameof(provider)),
        };
    }

    [Theory]
    [InlineData(DatabaseProvider.PostgreSql, 6)]
    [InlineData(DatabaseProvider.SqlServer, 6)]
    [InlineData(DatabaseProvider.Oracle, 1)]
    public void Contacts_Model_Matches_Exact_P03_Object_Counts_And_Has_Zero_Drift(
        DatabaseProvider provider,
        int expectedMigrationCount
    )
    {
        var (model, migrations, hasPending) = InspectProvider(provider);

        hasPending.Should().BeFalse($"provider {provider} must have zero pending EF model changes");
        Assert.EndsWith("_Init", Assert.Single(migrations.Migrations.Keys));
        using var retained = CreateContext(provider, retained: true);
        retained
            .GetService<IMigrationsAssembly>()
            .Migrations.Should()
            .HaveCount(expectedMigrationCount);

        var expectedSchema = provider == DatabaseProvider.Oracle ? "CONTACTS" : "contacts";
        var entityTypes = model
            .GetEntityTypes()
            .Where(e =>
                !e.IsOwned()
                || e.GetTableName() != e.FindOwnership()?.PrincipalEntityType.GetTableName()
            )
            .ToList();

        entityTypes.Select(e => e.GetTableName()).Distinct().Should().HaveCount(15);
        entityTypes
            .All(e => e.GetSchema() == expectedSchema)
            .Should()
            .BeTrue($"all 15 tables on {provider} must reside in schema {expectedSchema}");

        var storeTables = entityTypes
            .Select(e => StoreObjectIdentifier.Table(e.GetTableName()!, e.GetSchema()))
            .Distinct()
            .ToList();

        entityTypes.Count(e => e.FindPrimaryKey() is not null).Should().Be(15);
        entityTypes.SelectMany(e => e.GetForeignKeys()).Should().HaveCount(12);
        entityTypes.SelectMany(e => e.GetIndexes()).Should().HaveCount(27);
        entityTypes.SelectMany(e => e.GetIndexes()).Count(i => i.IsUnique).Should().Be(10);
        entityTypes.SelectMany(e => e.GetCheckConstraints()).Should().HaveCount(1);

        var tableNames = storeTables.Select(t => t.Name).ToList();
        tableNames.Should().NotContain("PartyLookupSearchTerms");
        tableNames
            .Any(n => n.Contains("party", StringComparison.OrdinalIgnoreCase))
            .Should()
            .BeFalse($"no physical table on {provider} may retain a 'party' token");
    }

    [Fact]
    public void Contacts_Rls_Registry_Uses_Contacts_With_4_Strict_And_8_HybridStrict_Domain_Tables()
    {
        var registry = new RlsPolicyRegistry();
        RlsPolicyRegistry.AllModuleNames.Should().Contain("Contacts").And.NotContain("PartyKernel");

        var specs = registry.AllSpecs.Where(s => s.ModuleName == "Contacts").ToList();
        specs.Should().HaveCount(15);
        specs
            .Count(s => s.Tier == Core.Domain.RowLevelSecurity.RlsTableTier.StrictTenant)
            .Should()
            .Be(4);
        specs
            .Count(s => s.Tier == Core.Domain.RowLevelSecurity.RlsTableTier.HybridStrict)
            .Should()
            .Be(8);
    }

    [Fact]
    public void PostgreSql_Rename_Migration_Is_Reversible_Zero_Drop_Quotes_Mixed_Case_And_Ends_With_Semicolons()
    {
        var sql = ReadMigration(
            "Contacts",
            "PostgreSql",
            "20261226000100_RenamePartyKernelToContacts.cs"
        );

        sql.Should().NotContain("DropTable(");
        sql.Should().NotContain("CreateTable(");
        sql.Should().NotContain("DropColumn(");
        sql.Should().NotContain("AddColumn(");
        sql.Should().NotContain("TRUNCATE", "rename migration must never truncate data");
        sql.Should().Contain("\"PartyLookupSearchTerms\"");
        sql.Should().Contain("IX_contact_lookup_search_terms_tenant_id_contact_type_profile_~");
        sql.Should().Contain("migrationBuilder.RenameTable(");
        sql.Should().Contain("migrationBuilder.RenameColumn(");
        sql.Should().Contain("migrationBuilder.RenameIndex(");

        // Every raw Sql($"""...""") / Sql($$"""...""") / Sql("""...""") payload must terminate with a semicolon.
        var matches = Regex.Matches(
            sql,
            @"migrationBuilder\.Sql\(\s*(?:\${1,2})?""""""([\s\S]*?)""""""",
            RegexOptions.Multiline
        );
        matches
            .Count.Should()
            .BeGreaterThan(0, "expected raw SQL blocks in PostgreSQL rename migration");
        foreach (Match m in matches)
        {
            var body = m.Groups[1].Value.Trim();
            Assert.True(
                body.EndsWith(";", StringComparison.Ordinal),
                "PostgreSQL Sql() statement must terminate with ';'"
            );
        }
    }

    [Theory]
    [InlineData(
        false,
        "partykernel",
        "PartyTenantUsages",
        "CK_party_tenant_usages_used_nonnegative"
    )]
    [InlineData(
        true,
        "contacts",
        "ContactTenantUsages",
        "CK_contact_tenant_usages_used_nonnegative"
    )]
    public void SqlServer_Cutover_Allows_Only_The_Trusted_Local_Usage_Check(
        bool rollback,
        string schema,
        string table,
        string constraint
    )
    {
        using var context = CreateContext(DatabaseProvider.SqlServer, retained: true);
        const string previous = "20261222193338_PreserveOperationalUserLink";
        const string cutover = "20261226000105_RenamePartyKernelToContacts";
        var sql = context
            .GetService<IMigrator>()
            .GenerateScript(rollback ? cutover : previous, rollback ? previous : cutover);

        var start = sql.IndexOf("FROM sys.sql_expression_dependencies", StringComparison.Ordinal);
        var end = sql.IndexOf("THROW 51202", StringComparison.Ordinal);
        (start >= 0 && end > start).Should().BeTrue("expected the schema binding guard");
        var guard = sql[start..end];
        guard.Should().Contain("INNER JOIN sys.objects AS tgt ON d.referenced_id = tgt.object_id");
        guard.Should().Contain($"SCHEMA_ID(N'{schema}')");
        guard.Should().Contain("AND NOT EXISTS");
        guard.Should().Contain("FROM sys.check_constraints AS ck");
        guard.Should().Contain("ck.object_id = d.referencing_id");
        guard.Should().Contain("ck.parent_object_id = tgt.object_id");
        guard.Should().Contain($"tgt.name = N'{table}'");
        guard.Should().Contain($"ck.name = N'{constraint}'");
        guard
            .Should()
            .Contain("d.referenced_minor_id = COLUMNPROPERTY(tgt.object_id, N'Used', 'ColumnId')");
        guard.Should().Contain("ck.is_disabled = 0");
        guard.Should().Contain("ck.is_not_trusted = 0");
    }

    [Fact]
    public void SqlServer_Rename_Migration_Fails_Closed_Without_Dropping_Security_Policies()
    {
        var sql = ReadMigration(
            "Contacts",
            "SqlServer",
            "20261226000105_RenamePartyKernelToContacts.cs"
        );

        sql.Should().NotContain("DropTable(");
        sql.Should().NotContain("CreateTable(");
        sql.Should().NotContain("DROP SECURITY POLICY");
        sql.Should().Contain("VIEW DEFINITION");
        sql.Should().Contain("is_schema_bound = 1");
        sql.Should().Contain("is_schema_bound_reference = 1");
        sql.Should().Contain("THROW 51200");
        sql.Should().Contain("THROW 51201");
        sql.Should().Contain("THROW 51202");
        sql.Should().Contain("migrationBuilder.RenameTable(");
        sql.Should().Contain("migrationBuilder.RenameColumn(");
        sql.Should().Contain("migrationBuilder.RenameIndex(");
        sql.Should().NotContain("TRUNCATE");
    }

    [Fact]
    public void Oracle_Init_Checks_Source_And_Rollback_Visibility_Before_Ddl()
    {
        using var context = CreateContext(DatabaseProvider.Oracle);
        var assembly = context.GetService<IMigrationsAssembly>();
        var init = assembly.CreateMigration(
            Assert.Single(assembly.Migrations.Values),
            context.Database.ProviderName!
        );

        var up = Assert.IsType<SqlOperation>(init.UpOperations.First()).Sql;
        Assert.Contains("ALL_USERS", up);
        Assert.Contains("ALL_OBJECTS", up);
        Assert.Contains("PARTYKERNEL", up);
        Assert.Contains("-20201", up);
        var down = Assert.IsType<SqlOperation>(init.DownOperations.First()).Sql;
        Assert.Contains("ALL_TABLES", down);
        Assert.Contains("ALL_POLICIES", down);
        Assert.Contains("-20202", down);
        var tables = init.UpOperations.OfType<CreateTableOperation>().Select(t => t.Name).ToList();
        Assert.Equal(15, tables.Count);
        foreach (var table in tables)
        {
            Assert.Contains($"'{table}'", up);
            Assert.Contains($"'{table}'", down);
        }
    }

    [Fact]
    public void Oracle_InitialContacts_Fails_Closed_On_Unremapped_Upgrade_And_NonEmpty_Down()
    {
        var sql = ReadMigration("Contacts", "Oracle", "20261226000110_InitialContacts.cs");

        sql.Should().Contain("-20201");
        sql.Should().Contain("-20202");
        sql.Should().Contain("PARTYKERNEL");
        sql.Should().Contain("CONTACTS");
        sql.Should().Contain("CONTACT_LOOKUP_SEARCH_TERMS");
        var codeBody = sql[
            sql.IndexOf("partial class InitialContacts", StringComparison.Ordinal)..
        ];
        codeBody.Should().NotContain("PartyLookupSearchTerms");
    }

    [Theory]
    [InlineData(
        "Entitlements",
        "SqlServer",
        "20261226000305_PreserveContactsEntitlements.cs",
        "quota_reservation_leases"
    )]
    [InlineData(
        "Entitlements",
        "Oracle",
        "20261226000310_PreserveContactsEntitlements.cs",
        "quota_reservation_leases"
    )]
    public void Entitlements_Companion_Preserves_Lowercase_Lease_Table_Name(
        string module,
        string provider,
        string file,
        string expectedToken
    )
    {
        var content = ReadMigration(module, provider, file);
        content.Should().Contain(expectedToken);
        content.Should().NotContain("QuotaReservationLeases");
        content.Should().NotContain("QUOTA_RESERVATION_LEASES");
    }

    [Theory]
    [InlineData("Identity", "Oracle", "20261226000210_PreserveContactsIdentityGrants.cs")]
    [InlineData("Entitlements", "Oracle", "20261226000310_PreserveContactsEntitlements.cs")]
    [InlineData("CustomFields", "Oracle", "20261226000410_PreserveContactsCustomFieldsKeys.cs")]
    [InlineData("Media", "Oracle", "20261226000510_PreserveContactsMediaKeys.cs")]
    [InlineData("Compliance", "Oracle", "20261226000610_PreserveContactsComplianceKeys.cs")]
    [InlineData("WorkManagement", "Oracle", "20261226000710_PreserveContactsWorkManagementKeys.cs")]
    public void Oracle_Companion_Migrations_Fail_Closed_On_Disabled_Vpd_And_Require_Binary_Nls(
        string module,
        string provider,
        string file
    )
    {
        var content = ReadMigration(module, provider, file);
        content.Should().Contain("EXEMPT ACCESS POLICY");
        content.Should().Contain("NLS_COMP");
        content.Should().Contain("NLS_SORT");
        content.Should().NotContain("ENABLE = 'YES'");
        content.Should().NotContain("ENABLE='YES'");
        content.Should().NotContain("DROP ");
        content.Should().NotContain("TRUNCATE ");
        content.Should().NotContain("ALTER SCHEMA");
    }

    [Theory]
    [InlineData("PostgreSql", "20261226000200_PreserveContactsIdentityGrants.cs")]
    [InlineData("SqlServer", "20261226000205_PreserveContactsIdentityGrants.cs")]
    [InlineData("Oracle", "20261226000210_PreserveContactsIdentityGrants.cs")]
    public void Identity_Companion_Retains_ContactPoints_MergeCandidates_And_Does_Not_Rewrite_AuditLogs(
        string provider,
        string file
    )
    {
        var content = ReadMigration("Identity", provider, file);
        content.Should().Contain("contact-points");
        content.Should().Contain("merge-candidates");
        content.Should().Contain("parties.audit");
        content.Should().NotContain("UPDATE identity.audit_logs");
        content.Should().NotContain("UPDATE [identity].[AuditLogs]");
        content.Should().NotContain("UPDATE \"IDENTITY\".\"AUDIT_LOGS\"");
    }

    [Theory]
    [InlineData(
        "PostgreSql",
        "20261226000200_PreserveContactsIdentityGrants.cs",
        "identity.role_permissions",
        "identity.user_group_restrictions",
        "restricted_fields_json",
        "row_security_active"
    )]
    [InlineData(
        "SqlServer",
        "20261226000205_PreserveContactsIdentityGrants.cs",
        "[identity].[RolePermissions]",
        "[identity].[UserGroupRestrictions]",
        "RestrictedFieldsJson",
        "is_schema_bound = 1"
    )]
    [InlineData(
        "Oracle",
        "20261226000210_PreserveContactsIdentityGrants.cs",
        "\"IDENTITY\".\"ROLE_PERMISSIONS\"",
        "\"IDENTITY\".\"USER_GROUP_RESTRICTIONS\"",
        "RESTRICTED_FIELDS_JSON",
        "EXEMPT ACCESS POLICY"
    )]
    public void Identity_Companion_Rewrites_Contacts_Fls_RestrictedFieldsJson_FailClosed(
        string provider,
        string file,
        string rolePermsTable,
        string groupRestrictionsTable,
        string columnName,
        string visibilityGuard
    )
    {
        var content = ReadMigration("Identity", provider, file);
        content.Should().Contain(rolePermsTable);
        content.Should().Contain(groupRestrictionsTable);
        content.Should().Contain(columnName);
        content.Should().Contain(visibilityGuard);
        content.Should().Contain("linkedAdminId");
        content.Should().Contain("linkedUserId");
        content.Should().Contain("partyId");
        content.Should().Contain("contactId");
        content.Should().Contain("sourcePartyId");
        content.Should().Contain("sourceContactId");
        content.Should().Contain("targetPartyId");
        content.Should().Contain("targetContactId");
        content.Should().Contain("primaryPartyId");
        content.Should().Contain("primaryContactId");
        content.Should().Contain("duplicatePartyId");
        content.Should().Contain("duplicateContactId");
        content.Should().Contain("2000");

        // Ensure FLS rewrites execute before permissions.resource / permission_code are renamed
        var flsIdx = content.IndexOf("SEC-P03-01: Rewrite", StringComparison.Ordinal);
        if (flsIdx < 0)
        {
            flsIdx = content.IndexOf("SEC-P03-01: Apply", StringComparison.Ordinal);
        }
        if (flsIdx < 0)
        {
            flsIdx = content.IndexOf("SEC-P03-01: Pass 1", StringComparison.Ordinal);
        }
        flsIdx.Should().BeGreaterThan(0, $"expected SEC-P03-01 ordering comment in {provider}");
        var permUpdateToken = provider switch
        {
            "PostgreSql" => "UPDATE identity.permissions p",
            "SqlServer" => "SET Resource = CASE WHEN cm.src IS NOT NULL",
            _ => "UPDATE \"IDENTITY\".\"PERMISSIONS\" SET",
        };
        content.IndexOf(permUpdateToken, StringComparison.Ordinal).Should().BeGreaterThan(flsIdx);
    }
}
