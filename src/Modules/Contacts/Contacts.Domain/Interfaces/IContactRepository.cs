using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Core.Domain.Abstractions;

namespace Contacts.Domain.Interfaces;

public sealed record ContactDirectorySummary(
    string? FullName,
    string? LegalName,
    string? PrimaryPhone,
    string? PrimaryEmail,
    IReadOnlyList<string> Roles
);

/// <summary>
/// Contact repository interface
/// </summary>
public interface IContactRepository : IRepository<Contact, Guid>
{
    /// <summary>
    /// Get paginated list of contacts with optional search
    /// </summary>
    Task<(IReadOnlyList<Contact> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        CancellationToken ct = default
    );

    Task<(IReadOnlyList<Contact> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search,
        ContactType? typeFilter,
        string? sortBy,
        bool searchContactPoints = true,
        CancellationToken ct = default
    ) => GetPagedAsync(page, pageSize, search, ct);

    Task<(IReadOnlyList<Contact> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search,
        ContactType? typeFilter,
        string? sortBy,
        bool searchContactPoints,
        bool searchTaxId,
        CancellationToken ct = default
    ) => GetPagedAsync(page, pageSize, search, typeFilter, sortBy, searchContactPoints, ct);

    Task<IReadOnlyDictionary<Guid, ContactDirectorySummary>> GetDirectorySummariesAsync(
        IReadOnlyCollection<Guid> contactIds,
        CancellationToken ct = default
    ) =>
        Task.FromResult<IReadOnlyDictionary<Guid, ContactDirectorySummary>>(
            new Dictionary<Guid, ContactDirectorySummary>()
        );
}
