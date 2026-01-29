# Deep Analysis & Internal Architecture Reference

> **Level**: Technical Architect / Senior Developer
> **Purpose**: Complete internal breakdown of the Template.CQRS system logic, patterns, and trade-offs.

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
We use **MediatR** behaviors to construct a pipeline around every request (AOP without external tools).

**Pipeline Order (Execution Flow):**
1.  **LoggingBehavior**: Logs entry/exit, timing, and errors (structured logging).
2.  **ValidationBehavior**: Runs `FluentValidation`. Throws `ValidationException` if invalid (caught by middleware).
3.  **TransactionBehavior**: Wraps commands in EF Core Transaction. Commits only if Handler succeeds.
4.  **Handler**: The actual business logic.

**Key Design Choice**:
*   *Why Behaviors?* Separation of concerns. Handlers don't know about transactions or logging.

### 1.3 Infrastructure Abstractions (`Core.Infrastructure`)
This layer binds abstract interfaces to concrete technologies.

- **Database Factory**:
  - `DatabaseOptions`: Uses the Strategy Pattern to inject the correct `DbContextOptions` (SQL/Oracle/Postgres) based on `appsettings.json`.
  - `AuditableEntityInterceptor`: Automatically populates audit fields using `ICurrentUser`.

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
- **Asynchronous**: Domain Events via MediatR `INotification`.

### 2.2 The Identity Module Breakdown
The `Identity` module acts as the "Gatekeeper".

- **Dynamic RBAC Model**:
  - `User` -> `Role` -> `Permission`
  - *Optimization*: Permissions are flattened into JWT Claims or cached.
  - `IPermissionChecker`: Checks `HasPermission(request.UserId, "invoices.create")`.
  - **Caching**: Permissions are cached in Redis/Memory for 10-30 mins to avoid DB hits on every request.

- **Auth Flow**:
  1.  Login -> `GenerateJwtToken`
  2.  Includes `sub` (User ID), `jti` (Token ID), `permissions` (List).
  3.  Refresh Token -> Opaque string stored in DB with hash.
  4.  **Security**: Refresh Token rotation is enforced (stealing a token only works once).

---

## 3. Data & Storage Strategy

### 3.1 Multi-Database Polyglot Support
We don't use simple conditional flags. We use **conditional DI registration**.
- `AddDatabase<TContext>`: Inspects config and registers the correct provider (MSSQL/Npgsql/Oracle) at startup.
- **Migration Strategy**: Each module can technically have its own usage, but we currently share one connection string schema.

### 3.2 File Storage (Internal Deep Dive)
The `FileService` uses a **Strategy Pattern** based on content type ("schemes").

- **Scheme-based Routing**:
  - `schema='images'` -> `uploads/images/` -> `.jpg, .png` -> Max 10MB
  - `schema='videos'` -> `uploads/videos/` -> `.mp4` -> Max 10GB
- **Chunked Uploads (`UploadService`)**:
  - Client sends small chunks -> Server appends to temp file.
  - **Atomic Commit**: File is moved to final destination only when `CompleteUploadAsync` is called.
  - Prevents half-uploaded corrupt files.

---

## 4. Performance & Scalability

### 4.1 Caching Strategy
A two-level cache system managed by `ICacheService`.

1.  **L1 (In-Memory)**: Fast, local. Used for very short-lived data.
2.  **L2 (Distributed - Redis)**: Shared. Used for Sessions, Permissions, Reference Data.

**Code Path**:
`CacheService.GetAsync` -> Checks Redis -> If Miss -> Fetches DB -> Sets Redis.

### 4.2 Background Processing
We use `IHostedService` for "Fire and Forget" tasks.

- **EmailQueue**:
  - `ConcurrentQueue<EmailMessage>` in memory.
  - **Worker**: Dequeues every 100ms.
  - *Trade-off*: In-memory queue is lost on crash. *Solution*: For critical jobs, move to Hangfire/RabbitMQ (extensibility point).

---

## 5. Security Deep Dive

### 5.1 ID Obfuscation
Rest APIs never expose `Guid`. They expose Encrypted Strings.
- **In**: `GET /users/U2FsdGVk...` -> Decrypt Middleware -> `Guid` -> Controller.
- **Out**: Controller -> `Guid` -> Result Filter -> Encrypt -> `U2FsdGVk...`.
- *Why?* Prevents scraping (e.g., `GET /users/1`, `GET /users/2`).

### 5.2 Token Security
- **Short-lived Access Tokens** (e.g., 15 mins).
- **Long-lived Refresh Tokens** (7 days).
- **Sliding Expiration**: Active users stay logged in.
- **Revocation**: Admin can ban a user -> `SecurityStamp` in DB changes -> Middleware rejects old JWTs immediately.

---

## 6. Critical Workflows (Sequence Diagrams)

### 6.1 Create Resource (with Validation & Transaction)
```mermaid
sequenceDiagram
    Client->>API: POST /invoices
    API->>MediatR: Send(Command)
    MediatR->>Validator: Validate()
    Validator-->>MediatR: Result (OK/Fail)
    MediatR->>TransactionBehavior: Begin Transaction
    TransactionBehavior->>Handler: Handle()
    Handler->>Repository: AddAsync()
    Handler-->>TransactionBehavior: Success
    TransactionBehavior->>Database: Commit()
    TransactionBehavior-->>API: Response
```

### 6.2 Login & Permission Check
```mermaid
sequenceDiagram
    Client->>API: POST /login
    API->>IdentityService: VerifyCredential
    IdentityService->>Database: Get User + Hash
    IdentityService-->>API: User ID
    API->>TokenService: GenerateToken(User)
    TokenService->>Database: Get Permissions
    TokenService-->>API: JWT (with Claims)
```
