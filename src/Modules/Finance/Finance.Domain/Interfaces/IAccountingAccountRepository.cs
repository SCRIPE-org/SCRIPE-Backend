using Core.Domain.Abstractions;
using Finance.Domain.Entities;

namespace Finance.Domain.Interfaces;

/// <summary>
      /// AccountingAccount repository interface
      /// </summary>
public interface IAccountingAccountRepository : IRepository<AccountingAccount, Guid>
      {
      Task<bool> CodeExistsAsync(Guid tenantId, Guid legalEntityId, string code, Guid? exceptId, CancellationToken ct = default);
      Task<bool> HasChildrenAsync(Guid tenantId, Guid accountId, CancellationToken ct = default);
      Task<bool> HasActiveChildrenAsync(Guid tenantId, Guid accountId, CancellationToken ct = default);
    Task<IReadOnlyList<AccountingAccount>> GetByIdsAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> ids,
        CancellationToken ct = default
    );
      Task<IReadOnlyList<AccountingAccount>> GetAllForLegalEntityAsync(
        Guid tenantId,
        Guid legalEntityId,
        CancellationToken ct = default
      );
      Task TouchTreeGuardAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default);
      void DiscardTreeGuard(Guid tenantId, Guid legalEntityId);
      /// <summary>
            /// Get paginated list of accountingAccounts with optional search
            /// </summary>
      Task<(IReadOnlyList<AccountingAccount> Items, int TotalCount)> GetPagedAsync(
            Guid tenantId,
            Guid legalEntityId,
            int page,
            int pageSize,
            string? search = null,
            int? accountType = null,
            bool? isActive = null,
            bool? isPostable = null,
            Guid? parentAccountId = null,
            bool rootsOnly = false,
            CancellationToken ct = default);
            }
