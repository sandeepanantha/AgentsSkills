---
name: mssql-rls-tenant-isolation
description: Enforce fail-closed, database-level multi-tenant data isolation in shared-schema Microsoft SQL Server with .NET Web API, EF Core, and Okta/Auth0 using mandatory route tenant enforcement, encrypted tenant envelopes, a closed Data Access Layer, DbConnectionInterceptor SESSION_CONTEXT binding, and SQL Server Row-Level Security (RLS).
---

# MSSQL Row-Level Security (RLS) Multi-Tenant Isolation

Use this skill whenever designing, scaffolding, auditing, or refactoring a shared-schema multi-tenant **.NET + Microsoft SQL Server** application to guarantee zero cross-tenant data leakage across EF Core, Dapper, raw SQL, stored procedures, and background jobs.

## Core Security Invariants (Non-Negotiable)

Never bypass or weaken any of these five boundaries:

1. **Separated AuthN and Tenant Resolution:** Authenticate identity via Okta/Auth0 JWT validation first; resolve the canonical internal `TenantId` in a separate `ITenantResolver` service. Never trust raw client headers (`X-Tenant-Id`) or route parameters without cryptographic claim/membership verification.
2. **Mandatory Tenant on Every API Route (Fail-Closed):** Apply a global `FallbackPolicy` / endpoint filter requiring a resolved tenant context on all routes by default. Non-tenant endpoints must explicitly opt out via `[AllowAnonymousTenant]`.
3. **Tamper-Proof Encrypted Tenant Envelope:** Seal the resolved `TenantId` using ASP.NET Core `ITimeLimitedDataProtector` (`SealedTenantContext`). Application code cannot instantiate or mutate raw tenant IDs.
4. **Closed Data Access Layer (DAL):** Keep `DbContext` constructors and raw `SqlConnection` factories `internal` to the DAL assembly. All application queries must enter through guarded DAL entry points that accept `SealedTenantContext`.
5. **SQL Server `SESSION_CONTEXT` + RLS Filter & Block Predicates:** Every pooled connection executes `EXEC sp_set_session_context @key = N'TenantId', @value = @tenantId, @read_only = 1;` immediately upon opening. Every tenant table is bound to a `WITH SCHEMABINDING` RLS `SECURITY POLICY` with both `FILTER` and `BLOCK` predicates.

## Step-by-Step Implementation Workflow

### Step 1: Configure Okta / Auth0 Authentication & Decoupled Tenant Resolution
- Configure JWT Bearer authentication (`AddAuthentication().AddJwtBearer(...)`) validating `Authority`, `Audience`, `ValidateIssuer`, `ValidateLifetime`, and `ValidateIssuerSigningKey`.
- Implement `ITenantResolver` (see `templates/TenantAuthenticationAndResolution.cs`) to extract the verified identity (`sub`) and tenant claim (`org_id` or custom namespaced claim), verify active tenant membership, and return a canonical `Guid TenantId`.

### Step 2: Enforce Mandatory Tenant Context Across All API Routes
- Register a global authorization policy via `options.FallbackPolicy` requiring `TenantRequiredRequirement` on every endpoint by default.
- Decorate only system health checks or externally signed webhooks with `[AllowAnonymousTenant]`.
- Ensure requests missing a valid resolved tenant short-circuit with `401 Unauthorized` or `403 Forbidden` before reaching endpoint handlers.

### Step 3: Seal the Tenant Context with Authenticated Encryption
- Wrap the resolved `TenantId`, `UserId`, and `CorrelationId` into a `SealedTenantContext` token protected by `IDataProtectionProvider.CreateProtector("TenantIsolation.Envelope.v1").ToTimeLimitedDataProtector()` (see `templates/ProtectedTenantEnvelope.cs`).
- Expose only `SealedTenantContext` via `ITenantContextAccessor` to controllers and domain services.

### Step 4: Lock Down the Closed Data Access Layer (DAL)
- Place `AppDbContext`, `TenantDbConnectionInterceptor`, and `TenantDataAccess` inside a dedicated `*.DataAccess` project/assembly (see `templates/ClosedDataAccessLayer.cs`).
- Mark `AppDbContext` constructors and `SqlConnection` helpers `internal`.
- Expose only `ITenantDataAccess.ExecuteAsync(...)` / `CreateDbContext(SealedTenantContext)` publicly so developers cannot open an unbound connection.
- Add an architecture unit test (`NetArchTest` or Roslyn analyzer) verifying no assembly outside `*.DataAccess` references `SqlConnection` or `AppDbContext` constructors directly.

### Step 5: Bind `SESSION_CONTEXT` via `DbConnectionInterceptor` & Apply SQL Server RLS
- Attach `TenantSessionContextInterceptor` (see `templates/TenantSessionContextInterceptor.cs`) to `DbContextOptionsBuilder.AddInterceptors(...)` and any Dapper connection factory.
- Immediately on `ConnectionOpened` / `ConnectionOpenedAsync`, execute:
  ```sql
  EXEC sp_set_session_context @key = N'TenantId', @value = @tenantId, @read_only = 1;
