using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Core.Infrastructure.Database;

/// <summary>
/// Database conventions that handle differences between SQL Server, Oracle, PostgreSQL.
/// Applies naming conventions, type mappings, and handles Bool/Guid compatibility.
/// </summary>
public static class DatabaseConventions
{
    /// <summary>
    /// Apply database-specific conventions to the model
    /// </summary>
    public static void ApplyConventions(ModelBuilder modelBuilder, DatabaseProvider provider, string? schema = null)
    {
        // Apply schema if specified
        if (!string.IsNullOrEmpty(schema))
        {
            modelBuilder.HasDefaultSchema(schema);
        }

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            // Apply table naming convention
            var tableName = entityType.GetTableName();
            if (tableName != null)
            {
                entityType.SetTableName(ConvertTableName(tableName, provider));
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

                // Handle Bool for Oracle (Oracle doesn't have native bool)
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
            DatabaseProvider.Oracle => name.ToUpperInvariant(),
            DatabaseProvider.PostgreSql => ToSnakeCase(name),
            _ => name
        };
    }

    private static string ConvertColumnName(string name, DatabaseProvider provider)
    {
        return provider switch
        {
            DatabaseProvider.Oracle => name.ToUpperInvariant(),
            DatabaseProvider.PostgreSql => ToSnakeCase(name),
            _ => name
        };
    }

    private static void ApplyBoolConversion(IMutableProperty property, DatabaseProvider provider)
    {
        if (provider == DatabaseProvider.Oracle)
        {
            // Oracle: Use NUMBER(1) with 0/1 for bool
            property.SetColumnType("NUMBER(1)");
            
            if (property.ClrType == typeof(bool))
            {
                property.SetValueConverter(new BoolToZeroOneConverter<int>());
            }
            else
            {
                property.SetValueConverter(new BoolToZeroOneConverter<int?>());
            }
        }
    }

    private static void ApplyGuidConversion(IMutableProperty property, DatabaseProvider provider)
    {
        if (provider == DatabaseProvider.Oracle)
        {
            // Oracle: Use RAW(16) for Guid
            property.SetColumnType("RAW(16)");
        }
    }

    private static void ApplyDateTimeConversion(IMutableProperty property, DatabaseProvider provider)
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

    private static void ApplyStringConversion(IMutableProperty property, DatabaseProvider provider)
    {
        var maxLength = property.GetMaxLength();

        if (provider == DatabaseProvider.Oracle)
        {
            // Oracle: VARCHAR2 with max 4000 chars, use CLOB for larger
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
        return string.Concat(
            name.Select((c, i) => 
                i > 0 && char.IsUpper(c) 
                    ? "_" + char.ToLower(c) 
                    : char.ToLower(c).ToString()
            )
        );
    }
}

/// <summary>
/// Value converter for bool to int (Oracle compatibility)
/// </summary>
public class BoolToZeroOneConverter<T> : ValueConverter<bool, T>
{
    public BoolToZeroOneConverter() : base(
        v => v ? (T)(object)1 : (T)(object)0,
        v => Convert.ToInt32(v) == 1)
    {
    }
}
