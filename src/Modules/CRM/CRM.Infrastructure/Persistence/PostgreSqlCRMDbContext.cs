using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.Persistence;

/// <summary>
/// PostgreSQL specific DbContext for CRM module.
/// </summary>
public sealed class PostgreSqlCRMDbContext : CRMDbContext
{
    public PostgreSqlCRMDbContext(
        DbContextOptions<PostgreSqlCRMDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}
