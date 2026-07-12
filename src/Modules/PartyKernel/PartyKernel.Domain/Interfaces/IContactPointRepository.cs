using Core.Domain.Abstractions;
using PartyKernel.Domain.Entities;

namespace PartyKernel.Domain.Interfaces;

/// <summary>
      /// ContactPoint repository interface
      /// </summary>
public interface IContactPointRepository : IRepository<ContactPoint, Guid>
      {
      /// <summary>
            /// Get paginated list of contactPoints with optional search
            /// </summary>
      Task<(IReadOnlyList<ContactPoint> Items, int TotalCount)> GetPagedAsync(
            int page,
            int pageSize,
            string? search = null,
            CancellationToken ct = default);
            }