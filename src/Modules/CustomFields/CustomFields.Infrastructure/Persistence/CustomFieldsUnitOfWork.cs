using Core.Infrastructure.Persistence;
using CustomFields.Application.Abstractions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Oracle.ManagedDataAccess.Client;

namespace CustomFields.Infrastructure.Persistence;

/// <summary>
/// CustomFields-specific Unit of Work.
/// Extends the core UnitOfWork to strictly inject and wrap CustomFieldsDbContext.
/// </summary>
public sealed class CustomFieldsUnitOfWork : UnitOfWork, ICustomFieldsUnitOfWork
{
    private readonly CustomFieldsDbContext _context;

    public CustomFieldsUnitOfWork(CustomFieldsDbContext context)
        : base(context)
    {
        _context = context;
    }

    /// <inheritdoc />
    public void ResetTracker() => _context.ChangeTracker.Clear();

    /// <inheritdoc />
    public bool IsUniqueConstraintViolation(Exception exception)
    {
        if (exception is not DbUpdateException dbEx)
        {
            return false;
        }

        for (
            var current = dbEx.InnerException;
            current is not null;
            current = current.InnerException
        )
        {
            if (current is PostgresException postgres)
            {
                return postgres.SqlState == PostgresErrorCodes.UniqueViolation;
            }

            if (current is SqlException sqlServer)
            {
                return sqlServer.Number is 2601 or 2627;
            }

            if (current is OracleException oracle)
            {
                return oracle.Number == 1;
            }

            if (
                current.Message.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase)
                || current.Message.Contains("duplicate", StringComparison.OrdinalIgnoreCase)
                || current.Message.Contains("unique constraint", StringComparison.OrdinalIgnoreCase)
            )
            {
                return true;
            }
        }

        return false;
    }

    /// <inheritdoc />
    public bool IsConcurrencyConflict(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is DbUpdateConcurrencyException)
            {
                return true;
            }
        }

        return false;
    }
}
