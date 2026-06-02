# Deep Analysis & Internal Architecture Reference

> **Level**: Technical Architect / Senior Developer
> **Purpose**: Complete internal breakdown of the Template.SCRIPE system logic, patterns, and trade-offs.

---

## 1. Core Kernel Internals (`src/Core`)

The Core layer is the immutable heart of the system. It enforces rules that no module can violate.

### 1.1 The Domain Abstraction Layer (`Core.Domain`)
Unlike traditional N-Tier, our Domain is not just POCOs. It is a **Rich Domain Model**.

- **Entity Hierarchy**:
  - `Entity<TId>`: Base class with equality overriding (`==` compares IDs).
  - `AuditableEntity<TId>`: Adds `CreatedBy`/`ModifiedBy`. Intercepted by EF Core `SaveChanges`.
  - `AggregateRoot<TId>`: The check-point for consistency. Raises `IDomainEvent`s.
  - `ISoftDeletable`: Logic filter `IsDeleted == false` automatically applied by Global Query Filters.

- **Primitives**:
  - `Result<T>`: Replaces exceptions for control flow. Enforces error handling.
  - `Error`: Typed error codes (e.g., `Error.NotFound`, `Error.Validation`) used for standardized API responses.

### 1.2 The Application Pipeline (`Core.Application`)
We use **AstraFlow** behaviors to construct a pipeline around every request (AOP without external tools).

**Pipeline Order (Execution Flow):**
1.  **LoggingBehavior**: Logs entry/exit, timing, and errors (structured logging).
2.  **ValidationBehavior**: Runs `FluentValidation`. Throws `ValidationException` if invalid (caught by middleware).
3.  **AuditBehavior**: Records command name, parameters, who executed it, and the result.
4.  **TransactionBehavior**: Wraps commands in EF Core Transaction. Commits only if Handler succeeds.
5.  **Handler**: The actual business logic.

**Key Design Choice**:
*   *Why Behaviors?* Separation of concerns. Handlers don't know about transactions, logging, or auditing.

### 1.3 Infrastructure Abstractions (`Core.Infrastructure`)
This layer binds abstract interfaces to concrete technologies.

- **Database Factory**:
  - `DatabaseOptions`: Uses the Strategy Pattern to inject the correct `DbContextOptions` (SQL/Oracle/Postgres) based on `appsettings.json`.
  - `AuditableEntityInterceptor`: Automatically populates audit fields using `ICurrentUser` AND records entity change diffs (old/new values).

- **Security Implementation**:
  - `IdEncryptionService`: Uses AES-256-CBC. Decorates APIs to obscure Sequential GUIDs (preventing ID enumeration attacks).

---

## 2. Modular Architecture Strategy

We follow the **Modular Monolith** pattern with strict boundaries.

### 2.1 Dependency Rules
1.  **Core** depends on NOTHING.
2.  **Modules** depend on **Core**.
3.  **Modules** do NOT depend on each other (compile-time isolation).

*How do Modules communicate?*
- **Synchronous**: Shared interfaces in `Core.Application.Abstractions` (like `IEmailSender`).
- **Asynchronous**: Domain Events via AstraFlow `INotification`.

### 2.2 The Identity Module Breakdown
The `Identity` module acts as the "Gatekeeper".

- **Dynamic RBAC Model**:
  - `Admin` → `AdminRole` → `Role` → `RolePermission` → `Permission`
  - *Key Architecture Decision*: Permissions are **NOT in JWT claims**. They are cached server-side.
  - `IAdminPermissionCache`: Stores permissions, restricted fields, and scopes per admin in Redis/Memory.
  - **Why?** Immediate permission revocation. If a role is updated, the cache is invalidated — the admin's next request sees the change without needing a new JWT.

- **Auth Flow**:
  1.  Login → Verify credentials → Check lockout → Check 2FA
  2.  `PrimeCache()` → Loads all permissions, roles, restricted fields, scopes into cache
  3.  Generate **lean JWT** (only `sub`, `username`, `tenantId`, `hierarchyPath`)
  4.  Generate refresh token (opaque string, stored hashed in DB)
  5.  **Security**: Refresh Token rotation is enforced (stealing a token only works once).

---

## 3. Data & Storage Strategy

### 3.1 Multi-Database Polyglot Support
We don't use simple conditional flags. We use **conditional DI registration**.
- `AddDatabase<TContext>`: Inspects config and registers the correct provider (MSSQL/Npgsql/Oracle) at startup.
- **Migration Strategy**: Each module can technically have its own usage, but we currently share one connection string schema.

### 3.2 File Storage (Internal Deep Dive)
The `FileService` uses a **Strategy Pattern** based on content type ("schemes").

- **Scheme-based Routing**:
  - `schema='images'` → `uploads/images/` → `.jpg, .png` → Max 10MB
  - `schema='videos'` → `uploads/videos/` → `.mp4` → Max 10GB
- **Chunked Uploads (`UploadService`)**:
  - Client sends small chunks → Server appends to temp file.
  - **Atomic Commit**: File is moved to final destination only when `CompleteUploadAsync` is called.
  - Prevents half-uploaded corrupt files.

---

## 4. Performance & Scalability

### 4.1 Caching Strategy
A two-level cache system managed by `ICacheService`.

1.  **L1 (In-Memory)**: Fast, local. Used for very short-lived data.
2.  **L2 (Distributed - Redis)**: Shared. Used for Sessions, Permissions, Reference Data.

**Code Path**:
`CacheService.GetAsync` → Checks Redis → If Miss → Fetches DB → Sets Redis.

**Permission Cache** (separate concern):
`IAdminPermissionCache` → Primed at login → Checked on every authorized request.

### 4.2 Background Processing
We use `IHostedService` for "Fire and Forget" tasks.

- **EmailQueue**:
  - `ConcurrentQueue<EmailMessage>` in memory.
  - **Worker**: Dequeues every 100ms.
  - *Trade-off*: In-memory queue is lost on crash. *Solution*: For critical jobs, move to Hangfire/RabbitMQ (extensibility point).

---

## 5. Security Deep Dive

### 5.1 ID Obfuscation
REST APIs never expose `Guid`. They expose Encrypted Strings.
- **In**: `GET /users/U2FsdGVk...` → Decrypt Middleware → `Guid` → Controller.
- **Out**: Controller → `Guid` → Result Filter → Encrypt → `U2FsdGVk...`.
- *Why?* Prevents scraping (e.g., `GET /users/1`, `GET /users/2`).

### 5.2 Token Security
- **Short-lived Access Tokens** (e.g., 1 hour).
- **Long-lived Refresh Tokens** (7 days).
- **Refresh Token Rotation**: New refresh token on every refresh (old one revoked).
- **Revocation**: Revoking a refresh token immediately kills the session.

### 5.3 Field-Level Security
`RolePermission.RestrictedFields` defines which entity fields a role **cannot** see:

```json
["salary", "ssn", "bankAccount"]
```

`FieldProjectionMiddleware` strips these from responses before they leave the server.

### 5.4 Data Scope
Each `RolePermission` has a `Scope`:
- **`All`**: Access all records within the admin's tenant hierarchy
- **`Own`**: Access only records created by or assigned to the admin

---

## 6. Audit Pipeline Deep Dive

Four audit sources feed into `IAuditService`:

```mermaid
flowchart TB
    AB["AuditBehavior<br/>(AstraFlow Pipeline)"] --> AS[AuditService]
    AEI["AuditableEntityInterceptor<br/>(EF Core)"] --> AS
    ML["Manual Logging<br/>(IAuditService.LogAsync)"] --> AS
    RL["RequestLoggingMiddleware<br/>(HTTP)"] --> AS
    AS --> DB[(AuditLog Table)]
    AS --> SH[SignalR Hub<br/>(Real-time)]
```

Each `AuditLog` record stores:
- Who, When, What, EntityType, EntityId
- `OldValues` + `NewValues` (JSON diffs for updates)
- `ChangedFields` list
- IP address, User-Agent

---

## 7. Critical Workflows (Sequence Diagrams)

### 7.1 Create Resource (with Validation & Transaction)
```mermaid
sequenceDiagram
    Client->>API: POST /invoices
    API->>AstraFlow: Send(Command)
    AstraFlow->>Validator: Validate()
    Validator-->>AstraFlow: Result (OK/Fail)
    AstraFlow->>AuditBehavior: Log Entry
    AstraFlow->>TransactionBehavior: Begin Transaction
    TransactionBehavior->>Handler: Handle()
    Handler->>Repository: AddAsync()
    Handler-->>TransactionBehavior: Success
    TransactionBehavior->>Database: Commit()
    AuditBehavior->>AuditService: Log Result
    TransactionBehavior-->>API: Response
```

### 7.2 Login & Permission Resolution
```mermaid
sequenceDiagram
    Client->>API: POST /login
    API->>Handler: AdminLoginCommand
    Handler->>Repository: GetByUsername()
    Handler->>Handler: Verify Password
    Handler->>Handler: Check Lockout
    alt 2FA Enabled
        Handler-->>Client: { requires2FA: true }
    else No 2FA
        Handler->>PermissionCache: PrimeCache(permissions, roles, restrictedFields, scopes)
        Handler->>JwtService: GenerateToken(lean claims only)
        Handler->>Repository: CreateRefreshToken()
        Handler->>AuditService: LogLoginSuccess()
        Handler-->>Client: { accessToken, refreshToken }
    end
```

---

## Related Docs

- [Architecture](architecture.md) — High-level overview
- [Authorization](authorization.md) — Full RBAC reference
- [Technical Reference](TECHNICAL_REFERENCE.md) — Security & infra reference
