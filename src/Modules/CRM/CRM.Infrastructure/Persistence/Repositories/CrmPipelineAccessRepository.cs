using CRM.Domain.Entities;
using CRM.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository for <see cref="CrmPipelineAccess"/> ACL entries.
/// </summary>
public sealed class CrmPipelineAccessRepository : ICrmPipelineAccessRepository
{
    private readonly CRMDbContext _context;

    public CrmPipelineAccessRepository(CRMDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<CrmPipelineAccess>> GetByPipelineAsync(
        Guid tenantId,
        Guid pipelineId,
        CancellationToken ct = default
    )
    {
        return await _context
            .PipelineAccessEntries.AsNoTracking()
            .Where(a =>
                !a.IsDeleted
                && a.TenantId == tenantId
                && a.PipelineId == pipelineId
                && a.RevokedAtUtc == null
            )
            .OrderByDescending(a => a.GrantedAtUtc)
            .ToListAsync(ct);
    }

    public async Task<CrmPipelineAccess?> GetByIdAsync(
        Guid tenantId,
        Guid id,
        CancellationToken ct = default
    )
    {
        return await _context.PipelineAccessEntries.FirstOrDefaultAsync(
            a => !a.IsDeleted && a.TenantId == tenantId && a.Id == id,
            ct
        );
    }

    public async Task<CrmPipelineAccess?> FindActiveEntryAsync(
        Guid tenantId,
        Guid pipelineId,
        string principalKind,
        Guid principalId,
        CancellationToken ct = default
    )
    {
        return await _context.PipelineAccessEntries.FirstOrDefaultAsync(
            a =>
                !a.IsDeleted
                && a.TenantId == tenantId
                && a.PipelineId == pipelineId
                && a.PrincipalKind == principalKind
                && a.PrincipalId == principalId
                && a.RevokedAtUtc == null,
            ct
        );
    }

    public async Task AddAsync(CrmPipelineAccess entry, CancellationToken ct = default)
    {
        await _context.PipelineAccessEntries.AddAsync(entry, ct);
    }
}
