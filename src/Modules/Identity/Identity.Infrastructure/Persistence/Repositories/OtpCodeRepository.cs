using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.RowLevelSecurity;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Domain.Specifications;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Otp Code Repository component within the identity, billing, or system layers.
/// </summary>
public class OtpCodeRepository : Repository<OtpCode, Guid>, IOtpCodeRepository
{
    /// <summary>
    /// Initializes a new instance of <see cref="OtpCodeRepository"/>.
    /// </summary>
    public OtpCodeRepository(IdentityDbContext context)
        : base(context) { }

    /// <inheritdoc />
    public override async Task<OtpCode> AddAsync(OtpCode entity, CancellationToken ct = default)
    {
        using var _ = BeginPreAuth(nameof(AddAsync));
        if (!entity.TenantId.HasValue)
        {
            if (entity.UserId.HasValue)
            {
                entity.TenantId = await Context
                    .Set<global::Identity.Domain.Entities.User>()
                    .AsNoTracking()
                    .IgnoreQueryFilters()
                    .Where(a => a.Id == entity.UserId.Value)
                    .Select(a => a.TenantId)
                    .FirstOrDefaultAsync(ct);
            }
            else if (entity.CustomerAccountId.HasValue)
            {
                entity.TenantId = await Context
                    .Set<CustomerAccount>()
                    .AsNoTracking()
                    .IgnoreQueryFilters()
                    .Where(u => u.Id == entity.CustomerAccountId.Value)
                    .Select(u => (Guid?)u.TenantId)
                    .FirstOrDefaultAsync(ct);
            }
        }

        return await base.AddAsync(entity, ct);
    }

    /// <inheritdoc />
    public async Task<OtpCode?> GetLatestValidAsync(
        string email,
        int purpose,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuth(nameof(GetLatestValidAsync));
        return await AsQueryable()
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(new OtpValidByEmailSpec(email, purpose))
            .OrderByDescending(o => o.ExpiresAt)
            .FirstOrDefaultAsync(ct);
    }

    /// <inheritdoc />
    public async Task<int?> TryIncrementAttemptsAsync(
        Guid otpId,
        string expectedCode,
        string expectedEmail,
        int purpose,
        DateTime at,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuth(nameof(TryIncrementAttemptsAsync));
        var normalizedEmail = expectedEmail.Trim().ToLowerInvariant();
        var changed = await Context
            .Set<OtpCode>()
            .IgnoreQueryFilters()
            .Where(otp =>
                otp.Id == otpId
                && otp.Code == expectedCode
                && otp.Email.ToLower() == normalizedEmail
                && otp.Purpose == purpose
                && !otp.IsDeleted
                && !otp.IsUsed
                && otp.ExpiresAt > at
                && otp.Attempts < otp.MaxAttempts
            )
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(otp => otp.Attempts, otp => otp.Attempts + 1),
                ct
            );

        if (changed != 1)
            return null;

        var otp = await LoadForAuditAsync(otpId, ct);
        if (otp is null)
            return null;

        var attempts = otp.Attempts;
        var entry = Context.Entry(otp);
        entry.Property(entity => entity.Attempts).OriginalValue = attempts - 1;
        entry.Property(entity => entity.Attempts).IsModified = true;
        otp.ModifiedAt = at;
        return attempts;
    }

    /// <inheritdoc />
    public async Task<bool> TryConsumeAsync(
        Guid otpId,
        string expectedCode,
        string expectedEmail,
        int purpose,
        DateTime at,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuth(nameof(TryConsumeAsync));
        var normalizedEmail = expectedEmail.Trim().ToLowerInvariant();
        var changed = await Context
            .Set<OtpCode>()
            .IgnoreQueryFilters()
            .Where(otp =>
                otp.Id == otpId
                && otp.Code == expectedCode
                && otp.Email.ToLower() == normalizedEmail
                && otp.Purpose == purpose
                && !otp.IsDeleted
                && !otp.IsUsed
                && otp.ExpiresAt > at
                && otp.Attempts < otp.MaxAttempts
            )
            .ExecuteUpdateAsync(setters => setters.SetProperty(otp => otp.IsUsed, true), ct);

        if (changed != 1)
            return false;

        var otp = await LoadForAuditAsync(otpId, ct);
        if (otp is null)
            return false;

        var entry = Context.Entry(otp);
        entry.Property(entity => entity.IsUsed).OriginalValue = false;
        entry.Property(entity => entity.IsUsed).IsModified = true;
        otp.ModifiedAt = at;
        return true;
    }

    /// <inheritdoc />
    public async Task<bool> TryConsumeByIdAsync(
        Guid otpId,
        string expectedEmail,
        int purpose,
        DateTime at,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuth(nameof(TryConsumeByIdAsync));
        var normalizedEmail = expectedEmail.Trim().ToLowerInvariant();
        var changed = await Context
            .Set<OtpCode>()
            .IgnoreQueryFilters()
            .Where(otp =>
                otp.Id == otpId
                && otp.Email.ToLower() == normalizedEmail
                && otp.Purpose == purpose
                && !otp.IsDeleted
                && !otp.IsUsed
                && otp.ExpiresAt > at
                && otp.Attempts < otp.MaxAttempts
            )
            .ExecuteUpdateAsync(setters => setters.SetProperty(otp => otp.IsUsed, true), ct);

        if (changed != 1)
            return false;

        var otp = await LoadForAuditAsync(otpId, ct);
        if (otp is not null)
        {
            var entry = Context.Entry(otp);
            entry.Property(entity => entity.IsUsed).OriginalValue = false;
            entry.Property(entity => entity.IsUsed).IsModified = true;
            otp.ModifiedAt = at;
        }

        return true;
    }

    private async Task<OtpCode?> LoadForAuditAsync(Guid otpId, CancellationToken ct)
    {
        var tracked = Context
            .ChangeTracker.Entries<OtpCode>()
            .FirstOrDefault(entry => entry.Entity.Id == otpId);
        if (tracked is not null)
        {
            await tracked.ReloadAsync(ct);
            return tracked.State == EntityState.Detached ? null : tracked.Entity;
        }

        return await Context
            .Set<OtpCode>()
            .IgnoreQueryFilters()
            .Where(otp => otp.Id == otpId && !otp.IsDeleted)
            .SingleOrDefaultAsync(ct);
    }

    /// <inheritdoc />
    public async Task<int> CountRecentAsync(
        string email,
        int purpose,
        DateTime since,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuth(nameof(CountRecentAsync));
        var normalizedEmail = email.Trim().ToLowerInvariant();
        return await AsNoTracking()
            .IgnoreQueryFilters()
            .Where(o => o.Email.ToLower() == normalizedEmail && o.Purpose == purpose)
            .Where(o => o.CreatedAt >= since)
            .CountAsync(ct);
    }

    /// <inheritdoc />
    public async Task InvalidateAllAsync(string email, int purpose, CancellationToken ct = default)
    {
        using var _ = BeginPreAuth(nameof(InvalidateAllAsync));
        var codes = await AsQueryable()
            .IgnoreQueryFilters()
            .Where(new OtpUnusedByEmailSpec(email, purpose))
            .ToListAsync(ct);

        foreach (var code in codes)
        {
            code.Invalidate();
        }
    }

    /// <inheritdoc />
    public async Task InvalidateAllForCustomerAccountAsync(
        Guid customerAccountId,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuth(nameof(InvalidateAllForCustomerAccountAsync));
        var codes = await AsQueryable()
            .IgnoreQueryFilters()
            .Where(new OtpUnusedByCustomerAccountSpec(customerAccountId))
            .ToListAsync(ct);

        foreach (var code in codes)
        {
            code.Invalidate();
        }
    }

    /// <inheritdoc />
    public async Task InvalidateAllForUserAsync(Guid userId, CancellationToken ct = default)
    {
        using var _ = BeginPreAuth(nameof(InvalidateAllForUserAsync));
        var codes = await AsQueryable()
            .IgnoreQueryFilters()
            .Where(new OtpUnusedByUserSpec(userId))
            .ToListAsync(ct);

        foreach (var code in codes)
        {
            code.Invalidate();
        }
    }

    /// <inheritdoc />
    public async Task CleanupExpiredAsync(CancellationToken ct = default)
    {
        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.BackgroundJob,
            "OtpCodeRepository.CleanupExpiredAsync"
        );
        var cutoff = DateTime.UtcNow.AddDays(-7);
        var expired = await AsQueryable()
            .IgnoreQueryFilters()
            .Where(new OtpExpiredBeforeSpec(cutoff))
            .ToListAsync(ct);

        DeleteRange(expired);
    }

    private static IDisposable BeginPreAuth(string op) =>
        RlsElevationScope.BeginAmbient(RlsElevationReason.PreAuthLookup, $"OtpCodeRepository.{op}");
}
