using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Repositories;

/// <summary>
/// EF Core implementation of IMessageTemplateRepository.
/// Supports tenant-specific template overrides — tenant templates take priority over global.
/// </summary>
public sealed class MessageTemplateRepository : IMessageTemplateRepository
{
    private readonly IdentityDbContext _db;

    public MessageTemplateRepository(IdentityDbContext db) => _db = db;

    public async Task<MessageTemplate?> GetByKeyAsync(
        string key,
        string language,
        Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        // Try tenant-specific first, then fall back to global
        if (tenantId.HasValue)
        {
            var tenantTemplate = await _db.MessageTemplates.FirstOrDefaultAsync(
                t =>
                    t.Key == key
                    && t.Language == language
                    && t.TenantId == tenantId
                    && !t.IsDeleted,
                ct
            );
            if (tenantTemplate != null)
                return tenantTemplate;
        }

        // Fall back to global template
        return await _db.MessageTemplates.FirstOrDefaultAsync(
            t => t.Key == key && t.Language == language && t.TenantId == null && !t.IsDeleted,
            ct
        );
    }

    public async Task<MessageTemplate?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        await _db.MessageTemplates.FirstOrDefaultAsync(t => t.Id == id && !t.IsDeleted, ct);

    public async Task<(IReadOnlyList<MessageTemplate> Items, int Total)> GetAllAsync(
        int page,
        int pageSize,
        string? search = null,
        CancellationToken ct = default
    )
    {
        var query = _db.MessageTemplates.Where(t => !t.IsDeleted);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.ToLower();
            query = query.Where(t =>
                t.Key.ToLower().Contains(s)
                || (t.Subject != null && t.Subject.ToLower().Contains(s))
                || (t.Description != null && t.Description.ToLower().Contains(s))
            );
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(t => t.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    public async Task AddAsync(MessageTemplate template, CancellationToken ct = default) =>
        await _db.MessageTemplates.AddAsync(template, ct);

    public Task DeleteAsync(MessageTemplate template, CancellationToken ct = default)
    {
        template.IsDeleted = true;
        return Task.CompletedTask;
    }
}
