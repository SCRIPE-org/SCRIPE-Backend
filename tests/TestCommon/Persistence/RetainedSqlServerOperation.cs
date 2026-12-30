using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;

namespace TestCommon.Persistence;

/// <summary>Executes a pinned SQL Server migration against a synthetic fixture without rewriting Init history.</summary>
public static class RetainedSqlServerOperation
{
    public static async Task ApplyAsync(DbContext context, Migration migration, bool reverse)
    {
        if (
            context.Database.ProviderName != "Microsoft.EntityFrameworkCore.SqlServer"
            || context.Database.CurrentTransaction is null
        )
        {
            throw new InvalidOperationException(
                "Retained operations require an active SQL Server test transaction."
            );
        }

        migration.ActiveProvider = context.Database.ProviderName;
        var operations = reverse ? migration.DownOperations : migration.UpOperations;
        var commands = context
            .GetService<IMigrationsSqlGenerator>()
            .Generate(operations, context.Model);
        if (commands.Count == 0 || commands.Any(command => command.TransactionSuppressed))
        {
            throw new InvalidOperationException("Expected transactional migration commands.");
        }

        var connection = context.GetService<IRelationalConnection>();
        foreach (var command in commands)
        {
            await command.ExecuteNonQueryAsync(connection);
        }
    }
}
