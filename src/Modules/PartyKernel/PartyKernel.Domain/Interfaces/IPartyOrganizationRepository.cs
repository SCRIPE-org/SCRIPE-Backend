using Core.Domain.Abstractions;
using PartyKernel.Domain.Entities;

namespace PartyKernel.Domain.Interfaces;

/// <summary>
      /// PartyOrganization repository interface
      /// </summary>
public interface IPartyOrganizationRepository : IRepository<PartyOrganization, Guid>
      {
      /// <summary>
            /// Get paginated list of partyOrganizations with optional search
            /// </summary>
      Task<(IReadOnlyList<PartyOrganization> Items, int TotalCount)> GetPagedAsync(
            int page,
            int pageSize,
            string? search = null,
            CancellationToken ct = default);
            }