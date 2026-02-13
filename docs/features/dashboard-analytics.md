# Dashboard & Analytics

> KPIs, login activity charts, event distribution, security events, and data exports.

---

## Overview

The dashboard provides a comprehensive overview of system activity with KPI summary cards, charts for login activity trends, event type distribution, security event monitoring, and top blocked IPs. All dashboard data can be exported in CSV, Excel, or PDF format.

---

## API Endpoints

| Method | Route | Permission | Description |
|--------|-------|------------|-------------|
| `GET` | `/api/dashboard/summary` | `dashboard.view` | KPI summary cards |
| `GET` | `/api/dashboard/login-activity` | `dashboard.view` | Login activity chart data |
| `GET` | `/api/dashboard/recent-changes` | `dashboard.view` | Recent entity changes |
| `GET` | `/api/dashboard/event-distribution` | `dashboard.view` | Event type pie chart |
| `GET` | `/api/dashboard/security-events` | `dashboard.view` | Security event summary |
| `GET` | `/api/dashboard/top-blocked-ips` | `dashboard.view` | Top blocked IPs |
| `GET` | `/api/dashboard/export/overview` | `dashboard.export` | Export overview (CSV/Excel/PDF) |
| `GET` | `/api/dashboard/export/analytics` | `dashboard.export` | Export analytics |
| `GET` | `/api/dashboard/export/security` | `dashboard.export` | Export security |

---

## Backend Implementation

### KPI Summary

Returns aggregate stats from audit logs and entity counts:

| KPI | Source |
|-----|--------|
| Total Admins | `AdminRepository.CountAsync()` |
| Active Sessions | `RefreshTokenRepository.CountActive()` |
| Today's Logins | Audit logs filtered by event type + date |
| Failed Login Attempts | Audit logs for failed auth events today |
| Total Tenants | `TenantRepository.CountAsync()` |
| Total Roles | `RoleRepository.CountAsync()` |

### Login Activity Chart

Returns time-series data for login attempts:

| Field | Description |
|-------|-------------|
| `Date` | Day/Hour bucket |
| `SuccessCount` | Successful logins |
| `FailureCount` | Failed attempts |
| `Period` | Grouped by `day`, `week`, or `month` |

### Event Distribution

Pie chart data grouping audit events by type:
- `Login` — authentication events
- `CRUD` — entity create/update/delete
- `Security` — lockouts, 2FA events, permission changes
- `System` — configuration changes

### Security Events

Timeline of security-relevant events:
- Account lockouts
- Failed 2FA attempts
- Permission escalation attempts
- Suspicious IP activity

### Top Blocked IPs

Aggregated from rate limiter and failed login audit logs:

| Field | Description |
|-------|-------------|
| `IpAddress` | The blocked IP |
| `BlockCount` | Number of times blocked |
| `LastBlockedAt` | Most recent block |
| `Reason` | Rate limit / failed auth |

### Export

Three export sections — each available in multiple formats:

| Section | Content | Formats |
|---------|---------|---------|
| Overview | KPIs + recent activity | CSV, Excel, PDF |
| Analytics | Charts + trends data | CSV, Excel, PDF |
| Security | Events + blocked IPs | CSV, Excel, PDF |

---

## Frontend Integration

### Module Structure

```
modules/system/dashboard/
├── src/
│   ├── data/repositories/      # DashboardRepository
│   └── presentation/
│       ├── viewmodels/
│       │   ├── useDashboardViewModel.ts      # Orchestrator
│       │   ├── useKPIViewModel.ts            # KPI cards
│       │   ├── useLoginChartViewModel.ts     # Login chart
│       │   └── useSecurityViewModel.ts       # Security events
│       ├── views/
│       │   └── DashboardView.tsx
│       └── components/
│           ├── KPICards.tsx
│           ├── LoginActivityChart.tsx
│           ├── EventDistributionChart.tsx
│           ├── SecurityEventsTable.tsx
│           └── TopBlockedIPsTable.tsx

modules/system/analytics/
├── src/
│   └── presentation/
│       ├── viewmodels/
│       │   └── useAnalyticsViewModel.ts
│       ├── views/
│       │   └── AnalyticsView.tsx
│       └── components/
│           └── AnalyticsCharts.tsx
```

### Charts

Charts use a chart library (Recharts) with:
- Line charts for login activity trends
- Pie/donut charts for event distribution
- Area charts for security event heatmaps
- Configurable date range filters

---

## Related Features

- [Audit Logging](audit-logging.md) — Raw audit data that powers dashboard analytics
- [Authentication](authentication.md) — Login events tracked in charts
