using Core.Infrastructure.Persistence;
using Finance.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using Npgsql;
using Oracle.ManagedDataAccess.Client;

namespace Finance.Infrastructure.Persistence;

/// <summary>
/// Finance-specific Unit of Work.
/// Extends the core UnitOfWork to strictly inject and wrap FinanceDbContext.
/// </summary>
public sealed class FinanceUnitOfWork : UnitOfWork, IFinanceUnitOfWork
{
    public FinanceUnitOfWork(FinanceDbContext context) : base(context)
    {
    }

    public bool IsUniqueConstraintViolation(DbUpdateException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        for (var current = exception.InnerException; current is not null; current = current.InnerException)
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
        }

        return false;
    }
}
