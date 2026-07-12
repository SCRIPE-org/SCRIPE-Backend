using Core.Domain.Abstractions;
using PartyKernel.Domain.Entities;

namespace PartyKernel.Domain.Interfaces;

/// <summary>
      /// PartyPerson repository interface
      /// </summary>
public interface IPartyPersonRepository : IRepository<PartyPerson, Guid>
      {
      /// <summary>
            /// Get paginated list of partyPeople with optional search
            /// </summary>
      Task<(IReadOnlyList<PartyPerson> Items, int TotalCount)> GetPagedAsync(
            int page,
            int pageSize,
            string? search = null,
            CancellationToken ct = default);
            }