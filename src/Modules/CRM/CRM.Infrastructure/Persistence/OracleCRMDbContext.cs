using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.Persistence;

/// <summary>
/// Oracle specific DbContext for CRM module.
/// </summary>
public sealed class OracleCRMDbContext : CRMDbContext
{
    public OracleCRMDbContext(
        DbContextOptions<OracleCRMDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}
