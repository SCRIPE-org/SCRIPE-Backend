using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Finance.Domain.Specifications;
using Finance.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Finance.Infrastructure.Persistence.Repositories;

/// <summary>
      /// AccountingAccount repository implementation
      /// </summary>
public class AccountingAccountRepository : Repository<AccountingAccount, Guid>, IAccountingAccountRepository
      {
      public AccountingAccountRepository(FinanceDbContext context)
      : base(context) { }

      public Task<bool> CodeExistsAsync(Guid tenantId, Guid legalEntityId, string code, Guid? exceptId, CancellationToken ct = default) =>
          AsNoTracking().AnyAsync(e => e.TenantId == tenantId && e.LegalEntityId == legalEntityId && e.Code == code && e.Id != exceptId, ct);

      public Task<bool> HasChildrenAsync(Guid tenantId, Guid accountId, CancellationToken ct = default) =>
          AsNoTracking().AnyAsync(e => e.TenantId == tenantId && e.ParentAccountId == accountId && !e.IsDeleted, ct);

      public Task<bool> HasActiveChildrenAsync(Guid tenantId, Guid accountId, CancellationToken ct = default) =>
          AsNoTracking().AnyAsync(e => e.TenantId == tenantId && e.ParentAccountId == accountId && !e.IsDeleted && e.IsActive, ct);

      public async Task<IReadOnlyList<AccountingAccount>> GetByIdsAsync(
          Guid tenantId,
          IReadOnlyCollection<Guid> ids,
          CancellationToken ct = default
      ) =>
          ids.Count == 0
              ? Array.Empty<AccountingAccount>()
              : await AsNoTracking()
                  .Where(e => e.TenantId == tenantId && ids.Contains(e.Id) && !e.IsDeleted)
                  .ToListAsync(ct);

      public async Task TouchTreeGuardAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default)
      {
          var guard = await Context.Set<AccountingTreeGuard>().SingleOrDefaultAsync(
              x => x.TenantId == tenantId && x.LegalEntityId == legalEntityId, ct);
          if (guard is null)
              Context.Set<AccountingTreeGuard>().Add(new AccountingTreeGuard { Id = Guid.NewGuid(), TenantId = tenantId, LegalEntityId = legalEntityId });
          else
              guard.Version++;
      }

      public void DiscardTreeGuard(Guid tenantId, Guid legalEntityId)
      {
          var entry = Context.ChangeTracker.Entries<AccountingTreeGuard>()
              .SingleOrDefault(x => x.Entity.TenantId == tenantId && x.Entity.LegalEntityId == legalEntityId);
          if (entry is null) return;
          if (entry.State == EntityState.Added)
              entry.State = EntityState.Detached;
          else
          {
              entry.CurrentValues.SetValues(entry.OriginalValues);
              entry.State = EntityState.Unchanged;
          }
      }

      public async Task<(IReadOnlyList<AccountingAccount> Items, int TotalCount)> GetPagedAsync(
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
            CancellationToken ct = default)
            {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 100);
            var query = AsNoTracking().Where(new NotDeletedSpec<AccountingAccount>())
                  .Where(e => e.TenantId == tenantId && e.LegalEntityId == legalEntityId);

                  if (accountType.HasValue) query = query.Where(e => e.AccountType == accountType.Value);
                  if (isActive.HasValue) query = query.Where(e => e.IsActive == isActive.Value);
                  if (isPostable.HasValue) query = query.Where(e => e.IsPostable == isPostable.Value);
                  if (parentAccountId.HasValue) query = query.Where(e => e.ParentAccountId == parentAccountId.Value);
                  if (rootsOnly) query = query.Where(e => e.ParentAccountId == null);

                  if (!string.IsNullOrEmpty(search))
                  {
                  query = query.Where(new AccountingAccountSearchSpec(search));
                  }

                  var totalCount = await query.CountAsync(ct);

                  var items = await query
                  .OrderBy(e => e.Code).ThenBy(e => e.Id)
                  .Skip((int)Math.Min((long)(page - 1) * pageSize, int.MaxValue))
                  .Take(pageSize)
                  .ToListAsync(ct);

                  return (items, totalCount);
                  }

      public async Task<IReadOnlyList<AccountingAccount>> GetAllForLegalEntityAsync(
          Guid tenantId,
          Guid legalEntityId,
          CancellationToken ct = default
      ) =>
          await AsNoTracking()
              .Where(new NotDeletedSpec<AccountingAccount>())
              .Where(e => e.TenantId == tenantId && e.LegalEntityId == legalEntityId)
              .OrderBy(e => e.Code)
              .ThenBy(e => e.Id)
              .ToListAsync(ct);
                  }

