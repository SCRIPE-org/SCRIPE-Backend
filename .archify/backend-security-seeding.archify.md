# Backend Security and Seeding Architecture

## Overview
SCRIPE backend enforces tenant isolation and secure seeding for all modules using the `IModuleSeeder` interface.

## Seeding Strategy
- **Production Seeders (`IModuleSeeder`):** Idempotent baseline data seeding for all provisioned tenants.
- **Development Seeders (`IModuleDevDataSeeder`):** Idempotent sample data seeding for realistic functional testing in the development environment.

## Tenant Isolation
- Tenants are resolved dynamically via `ITenantInfoResolver` during seeding.
- Every module owns its dedicated schema and must enforce `TenantId` filtering.

## Security
- 5-Layer defense (TLS, JWT, PBAC, Data Isolation, Audit Log).
