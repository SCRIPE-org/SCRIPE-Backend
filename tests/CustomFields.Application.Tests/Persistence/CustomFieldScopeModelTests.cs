using AstraFlow.Assertions;
using Core.Infrastructure.Database;
using CustomFields.Domain.Entities;
using CustomFields.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace CustomFields.Application.Tests.Persistence;

/// <summary>
/// Proves the scope invariant against each real relational provider model. The shared
/// in-memory test factory is intentionally not used: it cannot prove provider-specific
/// table/column/type metadata or check-constraint SQL.
/// </summary>
public sealed class CustomFieldScopeModelTests
{
    public static TheoryData<string> Providers => new() { "SqlServer", "PostgreSql", "Oracle" };

    public static TheoryData<
        string,
        string,
        string,
        string,
        string,
        string,
        string
    > ProviderCases =>
        new()
        {
            {
                "SqlServer",
                "CustomFields",
                "TenantId",
                "IsGloballyAvailable",
                "bit",
                "CK_CustomFields_TenantScope",
                "[TenantId] IS NULL OR [IsGloballyAvailable] = 0"
            },
            {
                "PostgreSql",
                "custom_fields",
                "tenant_id",
                "is_globally_available",
                "boolean",
                "CK_custom_fields_tenant_scope",
                "\"tenant_id\" IS NULL OR \"is_globally_available\" = FALSE"
            },
            {
                "Oracle",
                "CUSTOM_FIELDS",
                "TENANT_ID",
                "IS_GLOBALLY_AVAILABLE",
                "NUMBER(1)",
                "CK_CUSTOM_FIELDS_TENANT_SCOPE",
                "\"TENANT_ID\" IS NULL OR \"IS_GLOBALLY_AVAILABLE\" = 0"
            },
        };

    [Fact]
    public void New_custom_field_defaults_scope_flag_to_false()
    {
        new CustomField().IsGloballyAvailable.Should().BeFalse();
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public void Configured_provider_model_uses_false_database_default(string provider)
    {
        using var context = CreateContext(provider);
        var property = context
            .Model.FindEntityType(typeof(CustomField))!
            .FindProperty(nameof(CustomField.IsGloballyAvailable))!;

        property.IsNullable.Should().BeFalse();
        property.GetDefaultValue().Should().Be(false);
    }

    [Theory]
    [MemberData(nameof(ProviderCases))]
    public void Configured_provider_model_contains_exact_tenant_scope_metadata(
        string provider,
        string tableName,
        string tenantColumn,
        string scopeColumn,
        string storeType,
        string constraintName,
        string constraintSql
    )
    {
        using var context = CreateContext(provider);
        var designTimeModel = context.GetService<IDesignTimeModel>().Model;
        var entityType = designTimeModel.FindEntityType(typeof(CustomField))!;
        var storeObject = StoreObjectIdentifier.Table(tableName, entityType.GetSchema());

        entityType.GetTableName().Should().Be(tableName);
        entityType
            .FindProperty(nameof(CustomField.TenantId))!
            .GetColumnName(storeObject)
            .Should()
            .Be(tenantColumn);

        var scopeProperty = entityType.FindProperty(nameof(CustomField.IsGloballyAvailable))!;
        scopeProperty.GetColumnName(storeObject).Should().Be(scopeColumn);
        scopeProperty.GetColumnType(storeObject).Should().Be(storeType);

        var constraint = entityType.GetCheckConstraints().Should().ContainSingle().Which;
        constraint.Name.Should().Be(constraintName);
        constraint.Sql.Should().Be(constraintSql);
    }

    private static CustomFieldsDbContext CreateContext(string provider)
    {
        var databaseOptions = new DatabaseOptions { Provider = provider };

        return provider switch
        {
            "SqlServer" => new SqlServerCustomFieldsDbContext(
                new DbContextOptionsBuilder<SqlServerCustomFieldsDbContext>()
                    .UseSqlServer(
                        "Server=localhost;Database=custom_fields_model;Integrated Security=true;TrustServerCertificate=true"
                    )
                    .Options,
                databaseOptions
            ),
            "PostgreSql" => new PostgreSqlCustomFieldsDbContext(
                new DbContextOptionsBuilder<PostgreSqlCustomFieldsDbContext>()
                    .UseNpgsql(
                        "Host=localhost;Database=custom_fields_model;Username=dummy;Password=dummy"
                    )
                    .Options,
                databaseOptions
            ),
            "Oracle" => new OracleCustomFieldsDbContext(
                new DbContextOptionsBuilder<OracleCustomFieldsDbContext>()
                    .UseOracle(
                        "Data Source=localhost;User Id=dummy;Password=dummy",
                        options =>
                            options.UseOracleSQLCompatibility(
                                OracleSQLCompatibility.DatabaseVersion19
                            )
                    )
                    .Options,
                databaseOptions
            ),
            _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, null),
        };
    }
}
