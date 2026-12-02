using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Core.Infrastructure.Database;

/// <summary>
/// Database conventions that handle differences between SQL Server, Oracle, PostgreSQL.
/// Applies naming conventions only. Type mappings are handled by the providers natively.
/// </summary>
public static class DatabaseConventions
{
    /// <summary>
    /// Apply database-specific conventions to the model
    /// </summary>
    public static void ApplyConventions(
        ModelBuilder modelBuilder,
        DatabaseProvider provider,
        string? schema = null
    )
    {
        // Apply schema if specified
        if (!string.IsNullOrEmpty(schema))
        {
            modelBuilder.HasDefaultSchema(schema);
        }

        // Tracks conversion OUTPUTS produced so far in this pass. A table-split owned type
        // (OwnsOne/OwnsMany sharing its owner's table with no separate .ToTable(...)) has no
        // CLR BaseType, so the TPT/TPH guard below -- which compares against BaseType's table
        // name -- doesn't recognize it as "already handled" the way it does for real
        // inheritance. By the time the loop reaches it, GetTableName() already reflects the
        // owner's just-converted name (SetTableName mutates the live, shared model), so
        // without this check the (non-idempotent, on Oracle) conversion gets applied a second
        // time to its own output -- see DatabaseConventions bug, FacilityResourceProfile's
        // OperatingPolicy owned type. If a name was already produced as an output this pass,
        // it's already in its final form; skip converting it again.
        var alreadyConvertedTableNames = new HashSet<string>();

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            // Apply table naming convention (processes root entities and TPT derived entities; skips owned types sharing owner's table)
            if (!entityType.IsOwned())
            {
                var tableName = entityType.GetTableName();
                if (tableName != null)
                {
                    var baseTableName = entityType.BaseType?.GetTableName();
                    if (
                        (baseTableName == null || baseTableName != tableName)
                        && !alreadyConvertedTableNames.Contains(tableName)
                    )
                    {
                        var convertedTableName = ConvertTableName(tableName, provider);
                        alreadyConvertedTableNames.Add(convertedTableName);
                        entityType.SetTableName(convertedTableName);
                    }
                }
            }

            // Apply column conventions
            foreach (var property in entityType.GetProperties())
            {
                // Column naming
                var columnName = property.GetColumnName();
                if (columnName != null)
                {
                    property.SetColumnName(ConvertColumnName(columnName, provider));
                }

                // Handle Bool for Oracle (Oracle pre-23c doesn't support native BOOLEAN)
                // Set column type to NUMBER(1) for migrations, but NO value converter
                // The Oracle provider should handle the runtime conversion natively
                if (property.ClrType == typeof(bool) || property.ClrType == typeof(bool?))
                {
                    ApplyBoolConversion(property, provider);
                }

                // Handle Guid for Oracle (Oracle uses RAW(16))
                if (property.ClrType == typeof(Guid) || property.ClrType == typeof(Guid?))
                {
                    ApplyGuidConversion(property, provider);
                }

                // Handle DateTime precision
                if (property.ClrType == typeof(DateTime) || property.ClrType == typeof(DateTime?))
                {
                    ApplyDateTimeConversion(property, provider);
                }

                // Handle DateOnly for Oracle (CustomFields Wave 3.1 Task 3, ruling R6 --
                // see ApplyDateOnlyConversion's own comment for the reasoning and its limits)
                if (property.ClrType == typeof(DateOnly) || property.ClrType == typeof(DateOnly?))
                {
                    ApplyDateOnlyConversion(property, provider);
                }

                // Handle string max length for Oracle
                if (property.ClrType == typeof(string))
                {
                    ApplyStringConversion(property, provider);
                }
            }
        }
    }

    private static string ConvertTableName(string name, DatabaseProvider provider)
    {
        return provider switch
        {
            DatabaseProvider.Oracle => ToSnakeCase(name).ToUpperInvariant(),
            DatabaseProvider.PostgreSql => ToSnakeCase(name),
            _ => ToPascalCase(name),
        };
    }

    private static string ConvertColumnName(string name, DatabaseProvider provider)
    {
        return provider switch
        {
            DatabaseProvider.Oracle => ToSnakeCase(name).ToUpperInvariant(),
            DatabaseProvider.PostgreSql => ToSnakeCase(name),
            _ => ToPascalCase(name),
        };
    }

    private static void ApplyBoolConversion(IMutableProperty property, DatabaseProvider provider)
    {
        if (provider == DatabaseProvider.Oracle)
        {
            // Oracle pre-23ai doesn't support native BOOLEAN type in migrations
            // Use NUMBER(1) with 0/1 values
            // The UseOracleSQLCompatibility(DatabaseVersion19) in DatabaseExtensions.cs
            // handles query translation to use 0/1 instead of TRUE/FALSE literals
            property.SetColumnType("NUMBER(1)");
        }
    }

    private static void ApplyGuidConversion(IMutableProperty property, DatabaseProvider provider)
    {
        if (provider == DatabaseProvider.Oracle)
        {
            property.SetColumnType("RAW(16)");
        }
    }

    private static void ApplyDateTimeConversion(
        IMutableProperty property,
        DatabaseProvider provider
    )
    {
        switch (provider)
        {
            case DatabaseProvider.Oracle:
                property.SetColumnType("TIMESTAMP");
                break;
            case DatabaseProvider.SqlServer:
                property.SetColumnType("datetime2");
                break;
        }
    }

    private static void ApplyDateOnlyConversion(
        IMutableProperty property,
        DatabaseProvider provider
    )
    {
        if (provider == DatabaseProvider.Oracle)
        {
            // Oracle.EntityFrameworkCore 10.23.26100 has no native DateOnly type mapping at
            // all -- verified two ways. (1) The installed provider assembly has no
            // OracleDateOnly* type and no "DateOnly" token anywhere in it, unlike
            // OracleDateTimeTypeMapping/OracleDateTimeOffsetTypeMapping, which both exist.
            // (2) Empirically: `property.SetColumnType("DATE")` alone, with no converter,
            // makes `dotnet ef migrations add` FAIL outright for the Oracle context with
            // "The 'DateOnly?' property '...' could not be mapped to the database type
            // 'DATE' because the database provider does not support mapping 'DateOnly?'
            // properties to 'DATE' columns" -- this is R6's "NOT ESTABLISHED" question,
            // now established: no, not without a converter.
            //
            // The fix is R6's own named fallback ("fall back to DateTime? with a
            // normalisation invariant"), implemented as a value converter instead of an
            // actual C# property type change -- the CLR property stays DateOnly? uniformly
            // across all three providers (SqlServer/PostgreSql need no converter, they map
            // DateOnly natively to "date"), and only Oracle's model gets this converter,
            // piggy-backing on Oracle's own already-working DateTime mapping. The value
            // never carries a time component (TimeOnly.MinValue in, and the round trip
            // truncates to a date on the way back), so this is a lossless, deterministic
            // DateOnly <-> DateTime encoding, not a real date-arithmetic capability -- Oracle
            // stores it in a DATE column (forced below), which is Oracle's native temporal
            // type (date-with-second-precision, not a pure calendar date; Oracle has no
            // narrower one), so range predicates and sort order behave like real date
            // comparisons rather than string comparisons -- the actual defect this ruling
            // exists to fix (NVARCHAR2(10) lexical dates).
            //
            // Verified only by structural DDL inspection (`dotnet ef migrations add`
            // actually running the Oracle context's design-time model build, which is where
            // the failure above was caught) -- no Oracle engine is reachable in this
            // environment to prove the runtime parameter round-trip. If a real-engine apply
            // ever shows this does not round-trip cleanly, that is a named deviation from
            // R6, not a silent regression.
            //
            // Cross-module note: this branch also reaches
            // Integrations.Domain.Entities.ApiKeyDailyStats.Date, changing what it renders
            // on Oracle from NVARCHAR2(10) (a lexical string, current shipped behavior) to a
            // real DATE column via this same converter -- arguably a fix, but out of
            // CustomFields' ownership and not applied to the Integrations module's own
            // migrations by this task. Surfaced, not silently taken.
            property.SetValueConverter(
                new ValueConverter<DateOnly?, DateTime?>(
                    d => d.HasValue ? d.Value.ToDateTime(TimeOnly.MinValue) : null,
                    dt => dt.HasValue ? DateOnly.FromDateTime(dt.Value) : null
                )
            );
            property.SetColumnType("DATE");
        }
    }

    private static void ApplyStringConversion(IMutableProperty property, DatabaseProvider provider)
    {
        var maxLength = property.GetMaxLength();

        if (provider == DatabaseProvider.Oracle)
        {
            if (maxLength == null || maxLength > 4000)
            {
                property.SetColumnType("CLOB");
            }
            else
            {
                property.SetColumnType($"VARCHAR2({maxLength})");
            }
        }
    }

    private static string ToSnakeCase(string name)
    {
        if (string.IsNullOrEmpty(name))
            return name;

        return string.Concat(
            name.Select(
                (c, i) =>
                    i > 0 && char.IsUpper(c) ? "_" + char.ToLower(c) : char.ToLower(c).ToString()
            )
        );
    }

    private static string ToPascalCase(string name)
    {
        if (string.IsNullOrEmpty(name))
            return name;
        if (!name.Contains('_'))
            return name;

        var parts = name.Split('_', StringSplitOptions.RemoveEmptyEntries);
        return string.Concat(parts.Select(p => char.ToUpper(p[0]) + p[1..]));
    }
}
