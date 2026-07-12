using Core.Domain.Abstractions;
using PartyKernel.Domain.Entities;

namespace PartyKernel.Domain.Interfaces;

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
            }