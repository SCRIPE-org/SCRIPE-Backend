using System.Threading;
using Core.Domain.Entities;

namespace Core.Domain.Abstractions;

/// <summary>
/// Interface detailing the abstract methods and method signatures for handling message template repository actions.
/// </summary>
public interface IMessageTemplateRepository
{
    /// <summary>
    /// Get a template by key and language. Tenant-specific templates take priority over global ones.
    /// </summary>
    Task<MessageTemplate?> GetByKeyAsync(
        string key,
        string language,
        Guid? tenantId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get template by its ID.
    /// </summary>
    Task<MessageTemplate?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Get paginated list of all templates with optional filters.
    /// </summary>
    Task<(IReadOnlyList<MessageTemplate> Items, int Total)> GetAllAsync(
        int page,
        int pageSize,
        string? search = null,
        string? channel = null,
        string? category = null,
        string? language = null,
        bool? isActive = null,
        CancellationToken ct = default,
        Guid? tenantId = null
    );

    /// <summary>
    /// Add a new template.
    /// </summary>
    Task AddAsync(MessageTemplate messageTemplate, CancellationToken ct = default);

    /// <summary>
    /// Delete a template.
    /// </summary>
    Task DeleteAsync(MessageTemplate messageTemplate, CancellationToken ct = default);

    /// <summary>
    /// Persist pending changes to the store that owns <see cref="MessageTemplate"/>
    /// (<c>CommunicationDbContext</c>). Callers in <c>Core.Application</c> must use this instead of
    /// the ambient <c>IUnitOfWork</c>, which is bound to <c>IdentityDbContext</c>.
    /// </summary>
    Task SaveChangesAsync(CancellationToken ct = default);
}
