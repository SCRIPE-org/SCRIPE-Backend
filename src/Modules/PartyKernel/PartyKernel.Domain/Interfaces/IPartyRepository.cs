using Core.Domain.Abstractions;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;

namespace PartyKernel.Domain.Interfaces;

public sealed record PartyDirectorySummary(
    string? FullName,
    string? LegalName,
    string? PrimaryPhone,
    string? PrimaryEmail,
    IReadOnlyList<string> Roles);

/// <summary>
/// Party repository interface
/// </summary>
public interface IPartyRepository : IRepository<Party, Guid>
{
    /// <summary>
    /// Get paginated list of parties with optional search
    /// </summary>
    Task<(IReadOnlyList<Party> Items, int TotalCount)> GetPagedAsync(
          int page,
          int pageSize,
          string? search = null,
          CancellationToken ct = default);

    Task<(IReadOnlyList<Party> Items, int TotalCount)> GetPagedAsync(
          int page,
          int pageSize,
          string? search,
          PartyType? typeFilter,
          string? sortBy,
          bool searchContactPoints = true,
          CancellationToken ct = default) =>
        GetPagedAsync(page, pageSize, search, ct);

    Task<(IReadOnlyList<Party> Items, int TotalCount)> GetPagedAsync(
          int page,
          int pageSize,
          string? search,
          PartyType? typeFilter,
          string? sortBy,
          bool searchContactPoints,
          bool searchTaxId,
          CancellationToken ct = default) =>
        GetPagedAsync(page, pageSize, search, typeFilter, sortBy, searchContactPoints, ct);

    Task<IReadOnlyDictionary<Guid, PartyDirectorySummary>> GetDirectorySummariesAsync(
          IReadOnlyCollection<Guid> partyIds,
          CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyDictionary<Guid, PartyDirectorySummary>>(
            new Dictionary<Guid, PartyDirectorySummary>());
}