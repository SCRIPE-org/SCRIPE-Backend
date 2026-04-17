using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries;

// ──────────────────────────────────────────────────────────────────
// GET TENANT PLANS (Paginated)
// ──────────────────────────────────────────────────────────────────

public sealed class GetTenantPlansQueryHandler
    : IQueryHandler<GetTenantPlansQuery, PagedResult<TenantPlanListResponse>>
{
    private readonly ITenantPlanRepository _plans;
    private readonly IUserSubscriptionRepository _subs;
    private readonly IIdEncryptionService _enc;
    private readonly ILocalizer _l;

    public GetTenantPlansQueryHandler(
        ITenantPlanRepository plans,
        IUserSubscriptionRepository subs,
        IIdEncryptionService enc,
        ILocalizer localizer
    )
    {
        _plans = plans;
        _subs = subs;
        _enc = enc;
        _l = localizer;
    }

    public async Task<Result<PagedResult<TenantPlanListResponse>>> Handle(
        GetTenantPlansQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _enc.Decrypt(request.TenantId);
        var pageSize = Math.Min(request.PageSize, 100);

        var (items, total) = await _plans.GetPagedAsync(
            tenantId, request.Page, pageSize, request.Search, request.IsActive, ct
        );

        // Batch-resolve active subscriber counts to avoid N+1
        var planIds = items.Select(p => p.Id).ToList();
        var countTasks = planIds.Select(id => _subs.CountActiveByPlanAsync(id, ct));
        var counts = await Task.WhenAll(countTasks);
        var countMap = planIds.Zip(counts).ToDictionary(x => x.First, x => x.Second);

        var responses = items.Select(p => new TenantPlanListResponse(
            Id: _enc.Encrypt(p.Id),
            Name: p.Name,
            Description: p.Description,
            Price: p.Price,
            Currency: p.Currency,
            BillingCycle: p.BillingCycle.ToString(),
            IsActive: p.IsActive,
            IsPublic: p.IsPublic,
            TrialDays: p.TrialDays,
            MaxUsers: p.MaxUsers,
            SortOrder: p.SortOrder,
            ActiveSubscriberCount: countMap.GetValueOrDefault(p.Id, 0),
            CreatedAt: p.CreatedAt
        )).ToList();

        return new PagedResult<TenantPlanListResponse>(responses, total, request.Page, pageSize);
    }
}

// ──────────────────────────────────────────────────────────────────
// GET TENANT PLAN BY ID
// ──────────────────────────────────────────────────────────────────

public sealed class GetTenantPlanByIdQueryHandler
    : IQueryHandler<GetTenantPlanByIdQuery, TenantPlanResponse>
{
    private readonly ITenantPlanRepository _plans;
    private readonly IUserSubscriptionRepository _subs;
    private readonly IIdEncryptionService _enc;
    private readonly ILocalizer _l;

    public GetTenantPlanByIdQueryHandler(
        ITenantPlanRepository plans,
        IUserSubscriptionRepository subs,
        IIdEncryptionService enc,
        ILocalizer localizer
    )
    {
        _plans = plans;
        _subs = subs;
        _enc = enc;
        _l = localizer;
    }

    public async Task<Result<TenantPlanResponse>> Handle(
        GetTenantPlanByIdQuery request,
        CancellationToken ct
    )
    {
        var id = _enc.Decrypt(request.Id);
        var tenantId = _enc.Decrypt(request.TenantId);

        var plan = await _plans.GetWithFeaturesAsync(id, ct);
        if (plan == null || plan.TenantId != tenantId)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("plan"));

        var activeCount = await _subs.CountActiveByPlanAsync(id, ct);

        return MapToResponse(plan, activeCount);
    }

    private TenantPlanResponse MapToResponse(TenantPlan plan, int activeCount) =>
        new(
            Id: _enc.Encrypt(plan.Id),
            TenantId: _enc.Encrypt(plan.TenantId),
            Name: plan.Name,
            Description: plan.Description,
            Price: plan.Price,
            Currency: plan.Currency,
            BillingCycle: plan.BillingCycle.ToString(),
            IsActive: plan.IsActive,
            IsPublic: plan.IsPublic,
            TrialDays: plan.TrialDays,
            MaxUsers: plan.MaxUsers,
            SortOrder: plan.SortOrder,
            ActiveSubscriberCount: activeCount,
            CreatedAt: plan.CreatedAt,
            UpdatedAt: plan.ModifiedAt,
            Features: plan.Features.Select(f => new TenantPlanFeatureResponse(
                Id: _enc.Encrypt(f.Id),
                Key: f.Key,
                Value: f.Value,
                ValueType: f.ValueType.ToString(),
                DisplayName: f.DisplayName
            )).ToList()
        );
}

// ──────────────────────────────────────────────────────────────────
// GET USER SUBSCRIPTIONS (Paginated)
// ──────────────────────────────────────────────────────────────────

public sealed class GetUserSubscriptionsQueryHandler
    : IQueryHandler<GetUserSubscriptionsQuery, PagedResult<UserSubscriptionListResponse>>
{
    private readonly IUserSubscriptionRepository _subs;
    private readonly IIdEncryptionService _enc;

    public GetUserSubscriptionsQueryHandler(
        IUserSubscriptionRepository subs,
        IIdEncryptionService enc
    )
    {
        _subs = subs;
        _enc = enc;
    }

    public async Task<Result<PagedResult<UserSubscriptionListResponse>>> Handle(
        GetUserSubscriptionsQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _enc.Decrypt(request.TenantId);
        var pageSize = Math.Min(request.PageSize, 100);

        UserSubscriptionStatus? statusFilter = null;
        if (!string.IsNullOrWhiteSpace(request.Status) &&
            Enum.TryParse<UserSubscriptionStatus>(request.Status, true, out var parsed))
            statusFilter = parsed;

        Guid? planIdFilter = null;
        if (!string.IsNullOrWhiteSpace(request.PlanId))
            planIdFilter = _enc.Decrypt(request.PlanId);

        var (items, total) = await _subs.GetPagedAsync(
            tenantId, request.Page, pageSize,
            request.Search, statusFilter, planIdFilter, ct
        );

        var responses = items.Select(s => new UserSubscriptionListResponse(
            Id: _enc.Encrypt(s.Id),
            UserId: _enc.Encrypt(s.UserId),
            TenantPlanId: _enc.Encrypt(s.TenantPlanId),
            PlanName: s.TenantPlan?.Name ?? string.Empty,
            Status: s.Status.ToString(),
            StartedAt: s.StartedAt,
            ExpiresAt: s.ExpiresAt,
            TrialEndsAt: s.TrialEndsAt,
            IsExpiringSoon: s.IsExpiringSoon,
            DaysRemaining: s.DaysRemaining,
            CreatedAt: s.CreatedAt
        )).ToList();

        return new PagedResult<UserSubscriptionListResponse>(responses, total, request.Page, pageSize);
    }
}

// ──────────────────────────────────────────────────────────────────
// GET USER SUBSCRIPTION BY ID
// ──────────────────────────────────────────────────────────────────

public sealed class GetUserSubscriptionByIdQueryHandler
    : IQueryHandler<GetUserSubscriptionByIdQuery, UserSubscriptionResponse>
{
    private readonly IUserSubscriptionRepository _subs;
    private readonly IIdEncryptionService _enc;
    private readonly ILocalizer _l;

    public GetUserSubscriptionByIdQueryHandler(
        IUserSubscriptionRepository subs,
        IIdEncryptionService enc,
        ILocalizer localizer
    )
    {
        _subs = subs;
        _enc = enc;
        _l = localizer;
    }

    public async Task<Result<UserSubscriptionResponse>> Handle(
        GetUserSubscriptionByIdQuery request,
        CancellationToken ct
    )
    {
        var id = _enc.Decrypt(request.Id);
        var tenantId = _enc.Decrypt(request.TenantId);

        var sub = await _subs.GetByIdAsync(id, ct);
        if (sub == null || sub.TenantId != tenantId)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("subscription"));

        return MapToResponse(sub);
    }

    private UserSubscriptionResponse MapToResponse(UserSubscription sub) =>
        new(
            Id: _enc.Encrypt(sub.Id),
            UserId: _enc.Encrypt(sub.UserId),
            TenantId: _enc.Encrypt(sub.TenantId),
            TenantPlanId: _enc.Encrypt(sub.TenantPlanId),
            PlanName: sub.TenantPlan?.Name ?? string.Empty,
            Currency: sub.TenantPlan?.Currency ?? string.Empty,
            Price: sub.TenantPlan?.Price ?? 0,
            BillingCycle: sub.TenantPlan?.BillingCycle.ToString() ?? string.Empty,
            Status: sub.Status.ToString(),
            StartedAt: sub.StartedAt,
            ExpiresAt: sub.ExpiresAt,
            CancelledAt: sub.CancelledAt,
            TrialEndsAt: sub.TrialEndsAt,
            IsAutoRenew: sub.IsAutoRenew,
            IsActive: sub.IsActive,
            IsExpiringSoon: sub.IsExpiringSoon,
            DaysRemaining: sub.DaysRemaining,
            ExternalRef: sub.ExternalRef,
            Notes: sub.Notes,
            CreatedAt: sub.CreatedAt,
            UpdatedAt: sub.ModifiedAt
        );
}

// ──────────────────────────────────────────────────────────────────
// GET MY SUBSCRIPTION (Current User)
// ──────────────────────────────────────────────────────────────────

public sealed class GetMyUserSubscriptionQueryHandler
    : IQueryHandler<GetMyUserSubscriptionQuery, UserSubscriptionResponse?>
{
    private readonly IUserSubscriptionRepository _subs;
    private readonly IIdEncryptionService _enc;
    private readonly ICurrentUser _currentUser;

    public GetMyUserSubscriptionQueryHandler(
        IUserSubscriptionRepository subs,
        IIdEncryptionService enc,
        ICurrentUser currentUser
    )
    {
        _subs = subs;
        _enc = enc;
        _currentUser = currentUser;
    }

    public async Task<Result<UserSubscriptionResponse?>> Handle(
        GetMyUserSubscriptionQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _enc.Decrypt(request.TenantId);
        var userId = _currentUser.Id ?? Guid.Empty;
        if (userId == Guid.Empty)
            return Error.Unauthorized(ErrorCodes.Unauthorized, "Not authenticated.");

        var sub = await _subs.GetActiveForUserAsync(userId, tenantId, ct);
        if (sub == null) return (UserSubscriptionResponse?)null;

        return new UserSubscriptionResponse(
            Id: _enc.Encrypt(sub.Id),
            UserId: _enc.Encrypt(sub.UserId),
            TenantId: _enc.Encrypt(sub.TenantId),
            TenantPlanId: _enc.Encrypt(sub.TenantPlanId),
            PlanName: sub.TenantPlan?.Name ?? string.Empty,
            Currency: sub.TenantPlan?.Currency ?? string.Empty,
            Price: sub.TenantPlan?.Price ?? 0,
            BillingCycle: sub.TenantPlan?.BillingCycle.ToString() ?? string.Empty,
            Status: sub.Status.ToString(),
            StartedAt: sub.StartedAt,
            ExpiresAt: sub.ExpiresAt,
            CancelledAt: sub.CancelledAt,
            TrialEndsAt: sub.TrialEndsAt,
            IsAutoRenew: sub.IsAutoRenew,
            IsActive: sub.IsActive,
            IsExpiringSoon: sub.IsExpiringSoon,
            DaysRemaining: sub.DaysRemaining,
            ExternalRef: sub.ExternalRef,
            Notes: sub.Notes,
            CreatedAt: sub.CreatedAt,
            UpdatedAt: sub.ModifiedAt
        );
    }
}
