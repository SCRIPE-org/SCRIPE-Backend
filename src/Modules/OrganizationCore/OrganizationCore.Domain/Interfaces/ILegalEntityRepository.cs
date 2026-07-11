using Core.Domain.Abstractions;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Domain.Interfaces;

/// <summary>
      /// LegalEntity repository interface
      /// </summary>
public interface ILegalEntityRepository : IRepository<LegalEntity, Guid>
      {
      /// <summary>
            /// Get paginated list of legalEntities with optional search
            /// </summary>
      Task<(IReadOnlyList<LegalEntity> Items, int TotalCount)> GetPagedAsync(
            int page,
            int pageSize,
            string? search = null,
            CancellationToken ct = default);
            }