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

                // Handle string max length for Oracle
                if (property.ClrType == typeof(string))
                {
                    ApplyStringConversion(property, provider);
                }
            }
        }

        // Fix cascade/setNull conflicts for SQL Server
        // Must run AFTER all entity configurations are applied
        if (provider == DatabaseProvider.SqlServer)
        {
            FixSqlServerCascadeConflicts(modelBuilder);
        }
    }

    /// <summary>
    /// SQL Server does not allow CASCADE or SET NULL on:
    ///   1. Self-referencing foreign keys (Table → same Table)
    ///   2. Multiple cascade paths to the same target table
    ///
    /// This method detects both cases and downgrades the delete behavior
    /// to Restrict (NO ACTION), which works on all providers.
    ///
    /// PostgreSQL and Oracle handle these natively, so they keep SetNull/Cascade.
    /// </summary>
    private static void FixSqlServerCascadeConflicts(ModelBuilder modelBuilder)
    {
        var allForeignKeys = modelBuilder
            .Model.GetEntityTypes()
            .SelectMany(e => e.GetForeignKeys())
            .ToList();

        // ── 1. Self-referencing FKs ────────────────────────────────────
        foreach (var fk in allForeignKeys)
        {
            if (
                fk.DeclaringEntityType == fk.PrincipalEntityType
                && fk.DeleteBehavior is DeleteBehavior.Cascade or DeleteBehavior.SetNull
            )
            {
                fk.DeleteBehavior = DeleteBehavior.Restrict;
            }
        }

        // ── 2. Multiple cascade paths to the same target table ─────────
        // Group FKs by (source table, target table) so we can detect
        // when more than one FK from a source points at the same target
        // with a cascading action.
        var grouped = allForeignKeys
            .GroupBy(fk =>
                (Source: fk.DeclaringEntityType.Name, Target: fk.PrincipalEntityType.Name)
            )
            .Where(g => g.Count() > 1);

        foreach (var group in grouped)
        {
            var cascadingFks = group
                .Where(fk => fk.DeleteBehavior is DeleteBehavior.Cascade or DeleteBehavior.SetNull)
                .ToList();

            // If there are 2+ cascading actions to the same target, downgrade all but the first
            if (cascadingFks.Count > 1)
            {
                // Keep the first one (likely the "primary" FK), downgrade the rest
                foreach (var fk in cascadingFks.Skip(1))
                {
                    fk.DeleteBehavior = DeleteBehavior.Restrict;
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
            _ => name,
        };
    }

    private static string ConvertColumnName(string name, DatabaseProvider provider)
    {
        return provider switch
        {
            DatabaseProvider.Oracle => name.ToUpperInvariant(),
            DatabaseProvider.PostgreSql => ToSnakeCase(name),
            _ => name,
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
        return string.Concat(
            name.Select(
                (c, i) =>
                    i > 0 && char.IsUpper(c) ? "_" + char.ToLower(c) : char.ToLower(c).ToString()
            )
        );
    }
}
