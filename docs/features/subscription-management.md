# Subscription & Entitlements Management

> Full lifecycle subscription management with multi-currency pricing, promotion tracking, and cross-module integration.

---

## Overview

The Entitlements module manages tenant subscriptions, editions (plans), promotions, and feature entitlements. It supports the complete subscription lifecycle: assign, renew, convert trials, suspend, resume, cancel, and revoke — with full audit trail, multi-currency pricing, and cross-module event integration with the Identity module.

---

## Architecture

```mermaid
graph TB
    Edition[Edition/Plan] --> Subscription[TenantSubscription]
    Promotion[EditionPromotion] --> Subscription
    Subscription --> Tenant[Tenant - Identity Module]
    Subscription --> Features[Feature Entitlements]
    Subscription -->|Events| AdminStatus[Admin Activation/Deactivation]

    style Edition fill:#4f46e5,color:#fff
    style Subscription fill:#7c3aed,color:#fff
    style Promotion fill:#ec4899,color:#fff
    style Features fill:#10b981,color:#fff
    style AdminStatus fill:#f59e0b,color:#fff
```

### Subscription Lifecycle

```mermaid
stateDiagram-v2
    [*] --> Active : Assign
    Active --> Active : Renew (new row)
    Active --> Suspended : Suspend
    Active --> Canceled : Cancel
    Active --> Expired : Reconciliation
    Trialing --> Active : Convert Trial
    Trialing --> Expired : Trial Expires
    Suspended --> Active : Resume
    Suspended --> Canceled : Cancel
    Expired --> [*]
    Canceled --> [*]
```

---

## Key Entities

### TenantSubscription

| Field | Type | Description |
|-------|------|-------------|
| `TenantId` | Guid | The owning tenant |
| `EditionId` | Guid | The edition (plan) |
| `Type` | enum | Monthly, Yearly, Lifetime, Trial |
| `Status` | enum | Active, Trialing, Suspended, Canceled, Expired, GracePeriod |
| `StartDate` / `EndDate` | DateTime | Billing period |
| `Currency` | enum | Billing currency (USD, EUR, EGP, etc.) |
| `BaseAmount` | decimal | Edition base price (locked at creation) |
| `AdjustmentAmount` | decimal | Sum of override cost adjustments |
| `TotalAmount` | decimal | Final billed = Base + Adjustment - Promo |
| `TotalAmountUsd` | decimal | Normalized to USD for dashboard |
| `ExchangeRateToUsd` | decimal | Rate at time of creation (audit trail) |
| `PromotionDiscount` | decimal | Discount from applied promotion |
| `PromotionExpiresAt` | DateTime? | When promo discount expires (A1) |
| `ExpiryBehavior` | enum | Fallback, CancelImmediately, GracePeriod |
| `RefundType` / `RefundAmount` | - | Refund tracking on cancel/revoke |
| `ConcurrencyStamp` | Guid | Optimistic concurrency (E1) |

### Cross-Module: Admin.DeactivationReason (H1)

Tracks **why** an admin was deactivated, enabling smart reactivation:

| Reason | Set By | Resume Behavior |
|--------|--------|-----------------|
| `Manual` | Bulk admin status update | NOT reactivated on subscription resume |
| `SubscriptionSuspended` | Subscription suspend event | Reactivated on resume |
| `SubscriptionExpired` | Subscription expired event | NOT auto-reactivated |

---

## API Endpoints

| Method | Route | Permission | Description |
|--------|-------|------------|-------------|
| `POST` | `/api/subscriptions/assign` | `subscriptions.create` | Assign edition to tenant |
| `POST` | `/api/subscriptions/change` | `subscriptions.update` | Change to different edition |
| `POST` | `/api/subscriptions/renew` | `subscriptions.update` | Renew (creates new billing row) |
| `POST` | `/api/subscriptions/convert-trial` | `subscriptions.update` | Convert trial to paid plan |
| `POST` | `/api/subscriptions/suspend` | `subscriptions.update` | Suspend with optional fallback |
| `POST` | `/api/subscriptions/resume` | `subscriptions.update` | Resume or restore from downgrade |
| `POST` | `/api/subscriptions/cancel` | `subscriptions.update` | Cancel with refund options |
| `POST` | `/api/subscriptions/revoke` | `subscriptions.delete` | Revoke by subscription ID |
| `GET` | `/api/subscriptions/overview` | `subscriptions.view` | Global dashboard KPIs + list |

---

## Backend Implementation

### Renewal — New Row Pattern (B2)

Renewals create a **new `TenantSubscription` row** (Stripe pattern) instead of in-place overwrite:

1. Old subscription marked `Status=Expired`, `IsActive=false`
2. New row created with fresh `Id`, `StartDate=UtcNow`, recalculated pricing
3. Promotion carried forward only if `PromotionExpiresAt` hasn't passed (A1)
4. Fresh `ConcurrencyStamp` for optimistic concurrency (E1)

This preserves a **complete revenue audit trail** per billing cycle.

### Promotion Expiry (A1)

- `DurationDays > 0` on promotion → `PromotionExpiresAt` calculated at assign time
- On renewal: if `UtcNow > PromotionExpiresAt` → discount stripped (not carried forward)
- Null `PromotionExpiresAt` = promotion lasts forever

### Optimistic Concurrency (E1)

- `[ConcurrencyCheck] ConcurrencyStamp` on `TenantSubscription`
- Refreshed (`Guid.NewGuid()`) on every write operation
- Prevents race conditions (e.g., concurrent cancel + reconciliation)

### FluentValidation (G1)

All 8 subscription commands have dedicated validators in `SubscriptionCommandValidators.cs`:

| Validator | Key Rules |
|-----------|-----------|
| `AssignEditionCommandValidator` | TenantId, EditionId required; EndDate must be future |
| `ChangeEditionCommandValidator` | TenantId, NewEditionId required; PromoCode max 50 chars |
| `RenewSubscriptionCommandValidator` | Cannot renew as Trial type |
| `ConvertTrialCommandValidator` | Cannot convert to Trial type |
| `SuspendSubscriptionCommandValidator` | Reason required (3-500 chars); positive refund amount |
| `ResumeSubscriptionCommandValidator` | OverrideType must be valid enum |
| `CancelSubscriptionCommandValidator` | Reason max 500 chars; positive refund amount |
| `RevokeSubscriptionCommandValidator` | SubscriptionId required |

### Cross-Module Event Handlers (Identity Integration)

| Event | Identity Behavior |
|-------|-------------------|
| `SubscriptionSuspendedEvent` | Deactivate all tenant admins (`DeactivationReason="SubscriptionSuspended"`) + cascade to descendants |
| `SubscriptionResumedEvent` | Reactivate only admins where `DeactivationReason="SubscriptionSuspended"` (manually-deactivated stay off) |
| `SubscriptionExpiredEvent` | Deactivate all admins (`"SubscriptionExpired"`) + suspend tenant + cascade to all descendants |
| `SubscriptionChangedEvent` | Re-sync tenant permissions from edition, update `EditionName` |
| `SubscriptionCanceledEvent` | Clear stale `EditionName`, suspend tenant |

---

## Frontend Dashboard

### KPI Cards (Row 1 — Financial)

| Card | Source | Description |
|------|--------|-------------|
| MRR | Active Monthly + Yearly/12 | Monthly Recurring Revenue |
| Gross Revenue | All subscriptions | Total ever invoiced |
| Total Refunded | RefundAmount sum | Across all subscriptions |
| Net Revenue | Gross - Refunded | Actual retained revenue |

### KPI Cards (Row 2 — Counts)

Active, Trialing, Suspended, Canceled counts with click-to-filter.

### Charts

- **Status Distribution**: Doughnut with percentage legends
- **Type Distribution**: Monthly / Yearly / Lifetime / Trial
- **Revenue by Edition**: Horizontal bar chart

---

## Related Features

- [Tenant Management](tenant-management.md) — Tenants that own subscriptions
- [Admin Management](admin-management.md) — Admins affected by subscription events
- [Permission System](permission-system.md) — Edition-based permission pools
</CodeContent>
<parameter name="Complexity">5
