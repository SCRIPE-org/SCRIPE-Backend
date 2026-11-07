using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.Persistence;

/// <summary>
/// SQL Server specific DbContext for CRM module.
/// </summary>
public sealed class SqlServerCRMDbContext : CRMDbContext
{
    public SqlServerCRMDbContext(
        DbContextOptions<SqlServerCRMDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}
