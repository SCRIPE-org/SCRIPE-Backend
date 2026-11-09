using Communication.Infrastructure.Persistence;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Core.Domain.Specifications;
using Microsoft.EntityFrameworkCore;

namespace Communication.Infrastructure.Persistence.Repositories;

/// <summary>
/// Represents the MessageTemplateRepository type.
/// </summary>
public sealed class MessageTemplateRepository : IMessageTemplateRepository
{
    private readonly CommunicationDbContext _db;

    public MessageTemplateRepository(CommunicationDbContext db) => _db = db;

    public async Task<MessageTemplate?> GetByKeyAsync(
        string key,
        string language,
        Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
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
        string? channel = null,
        string? category = null,
        string? language = null,
        bool? isActive = null,
        CancellationToken ct = default,
        Guid? tenantId = null
    )
    {
        var query = _db
            .MessageTemplates.AsNoTracking()
            .Where(new NotDeletedSpec<MessageTemplate>());

        if (tenantId.HasValue)
        {
            query = query.Where(t => t.TenantId == tenantId.Value);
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
}
