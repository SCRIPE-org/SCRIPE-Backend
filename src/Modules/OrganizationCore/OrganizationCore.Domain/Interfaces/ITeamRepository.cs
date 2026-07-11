using Core.Domain.Abstractions;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Domain.Interfaces;

/// <summary>
      /// Team repository interface
      /// </summary>
public interface ITeamRepository : IRepository<Team, Guid>
      {
      /// <summary>
            /// Get paginated list of teams with optional search
            /// </summary>
      Task<(IReadOnlyList<Team> Items, int TotalCount)> GetPagedAsync(
            int page,
            int pageSize,
            string? search = null,
            CancellationToken ct = default);
            }