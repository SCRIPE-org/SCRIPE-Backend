# Security Policy (`SCRIPE-Backend`)

> **Proprietary Closed-Source Software:** `SCRIPE-Backend` is commercial, confidential software governed by [LICENSE](./LICENSE). Do **not** open public GitHub issues, pull requests, or discussions for security vulnerabilities.

## 1. Supported Versions

| Version / Branch | Supported | Status |
|---|---|---|
| `development` / active `.NET 10` (`AstraFlow 2.4.7`) stream | Yes | Active security maintenance |
| Older pre-release branches | No | Not supported |

---

## 2. Reporting a Vulnerability

Please report all backend security issues privately:

1. **GitHub Private Security Advisory (Preferred):** <https://github.com/SCRIPE-org/SCRIPE-Backend/security/advisories/new>
2. **Security Team Email:** `security@scripe.org` (Subject: `[SECURITY] SCRIPE-Backend — <Summary>`)

Include the affected module/controller/handler, reproduction steps, impact on tenant isolation or authorization, and any sanitized request/response traces.

### Response Timeline (CVSS-Driven)

| Milestone | SLA |
|---|---|
| Initial acknowledgment | Within **24 hours** |
| Triage & reproducibility assessment | Within **72 hours** |
| Critical (`CVSS >= 9.0`) patch target | Within **7 business days** |
| High (`CVSS 7.0–8.9`) patch target | Within **14 business days** |

---

## 3. Backend Defense-in-Depth Architecture

`SCRIPE-Backend` enforces a 5-layer security posture across all 21 sovereign modules:

1. **PBAC Authorization:** Endpoint-level `[BelongsToModule]`, `[Resource]`, `[PermissionRequired(...)]`, and `[AdminOnly]` enforcement backed by RoleGraph/policy caching.
2. **Multi-Tenant Isolation & Multi-DB RLS:** EF Core global query filters (`ApplyTenantFilters`), operational scope checks (`IOperationalScopeAccessResolver`), and database-enforced Row-Level Security (`SqlServer`, `PostgreSql`, `Oracle`) verified under non-superuser runtime roles.
3. **Field-Level Security & Audit Redaction:** `[AuditRedacted]` attributes and `IHasRestrictableFields` filtering plus `CsvFormulaGuard.Neutralize` on exports.
4. **Cryptographic Protection:** AES-GCM field encryption, key rotation/rewrap (`scripe crypto *`), and opaque ID binding via `[ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]` and `IIdEncryptionService` (`AllowLegacyPlaintextStringFallback = false`).
5. **3-TX Idempotency & Outbox/Inbox:** Mutating commands implement `IIdempotentCommand` (`IdempotencyContext.ResolveAmbientKey`) and `IRequireFeature`, backed by transactional outbox/inbox guarantees.

---

## 4. Production Hardening Checklist

- [ ] Replace all `Jwt.Secret`, `IdEncryption.Key`, and HMAC signing secrets with unique 256-bit keys (`scripe secrets generate`)
- [ ] Store secrets in `dotnet user-secrets` (dev) or `appsettings.Secrets.json` / environment variables (`SCRIPE_*`) — never commit secrets
- [ ] Verify Multi-DB RLS enforcement (`scripe db rls verify --all`) and zero `rolsuper`/`rolbypassrls` runtime privileges
- [ ] Disable Swagger UI, dev seeders, and verbose exception details in Production
- [ ] Restrict CORS origins and enforce TLS + rate limiting on all public auth/signup endpoints
- [ ] Run `scripe arch-check --target backend` and `scripe doctor --full` before release
