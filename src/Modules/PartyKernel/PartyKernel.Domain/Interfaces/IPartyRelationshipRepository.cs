using Core.Domain.Abstractions;
using PartyKernel.Domain.Entities;

namespace PartyKernel.Domain.Interfaces;

/// <summary>
      /// PartyRelationship repository interface
      /// </summary>
public interface IPartyRelationshipRepository : IRepository<PartyRelationship, Guid>
      {
      /// <summary>
            /// Get paginated list of partyRelationships with optional search
            /// </summary>
      Task<(IReadOnlyList<PartyRelationship> Items, int TotalCount)> GetPagedAsync(
            int page,
            int pageSize,
            string? search = null,
            CancellationToken ct = default);
            }