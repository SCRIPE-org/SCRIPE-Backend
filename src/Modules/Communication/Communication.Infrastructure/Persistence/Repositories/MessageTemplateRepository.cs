using Communication.Infrastructure.Persistence;
using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Core.Domain.Specifications;
using Microsoft.EntityFrameworkCore;

namespace Communication.Infrastructure.Persistence.Repositories;

/// <summary>
/// Repository for <see cref="MessageTemplate"/> supporting platform-global (<c>TenantId == null</c>)
/// visibility with tenant-specific override precedence across both HTTP and background scopes.
/// </summary>
public sealed class MessageTemplateRepository : IMessageTemplateRepository
{
    private readonly CommunicationDbContext _db;
    private readonly ICurrentUser? _currentUser;

    public MessageTemplateRepository(
        CommunicationDbContext db,
        ICurrentUser? currentUser = null
    )
    {
        _db = db;
        _currentUser = currentUser;
    }

    public async Task<MessageTemplate?> GetByKeyAsync(
        string key,
        string language,
        Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        // IgnoreQueryFilters: MessageTemplate supports global inheritance (TenantId == null)
        // alongside tenant-specific overrides, and callers include background jobs with no
        // ambient HttpContext. Explicit TenantId predicates enforce strict isolation here.
        if (tenantId.HasValue)
        {
            var tenantTemplate = await _db
                .MessageTemplates.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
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

        return await _db
            .MessageTemplates.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                t => t.Key == key && t.Language == language && t.TenantId == null && !t.IsDeleted,
                ct
            );
    }

    public async Task<MessageTemplate?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var query = _db
            .MessageTemplates.IgnoreQueryFilters()
            .Where(t => t.Id == id && !t.IsDeleted);

        if (_currentUser is not null)
        {
            var callerTenantId = _currentUser.TenantId;
            if (callerTenantId.HasValue)
            {
                query = query.Where(t => t.TenantId == callerTenantId || t.TenantId == null);
            }
            else if (!_currentUser.IsSuperAdmin)
            {
                query = query.Where(t => t.TenantId == null);
            }
        }

        return await query.FirstOrDefaultAsync(ct);
    }

    public async Task<(IReadOnlyList<MessageTemplate> Items, int Total)> GetAllAsync(
        int page,
        int pageSize,
        string? search = null,
        string? channel = null,
        string? category = null,
        string? language = null,
        bool? isActive = null,
        CancellationToken ct = default,
        Guid? tenantId = null
    )
    {
        var query = _db
            .MessageTemplates.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(new NotDeletedSpec<MessageTemplate>());

        if (tenantId.HasValue)
        {
            // Explicit tenantId is used by quota checks (Create/Clone) and must count only
            // templates owned by that tenant, never global platform templates.
            query = query.Where(t => t.TenantId == tenantId.Value);
        }
        else if (_currentUser is not null)
        {
            var callerTenantId = _currentUser.TenantId;
            if (callerTenantId.HasValue)
            {
                query = query.Where(t => t.TenantId == callerTenantId || t.TenantId == null);
            }
            else if (!_currentUser.IsSuperAdmin)
            {
                query = query.Where(t => t.TenantId == null);
            }
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(new MessageTemplateSearchSpec(search));
        }

        if (
            !string.IsNullOrWhiteSpace(channel)
            && Enum.TryParse<MessageChannel>(channel, true, out var channelEnum)
        )
        {
            query = query.Where(t => t.Channel == channelEnum);
        }

        if (!string.IsNullOrWhiteSpace(category))
        {
            var cat = category.Trim().ToLower();
            query = query.Where(t => t.Category != null && t.Category.ToLower().Contains(cat));
        }

        if (!string.IsNullOrWhiteSpace(language))
        {
            query = query.Where(t => t.Language == language);
        }

        if (isActive.HasValue)
        {
            query = query.Where(t => t.IsActive == isActive.Value);
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(t => t.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    public async Task AddAsync(MessageTemplate messageTemplate, CancellationToken ct = default) =>
        await _db.MessageTemplates.AddAsync(messageTemplate, ct);

    public Task DeleteAsync(MessageTemplate messageTemplate, CancellationToken ct = default)
    {
        messageTemplate.IsDeleted = true;
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken ct = default) => _db.SaveChangesAsync(ct);
}
