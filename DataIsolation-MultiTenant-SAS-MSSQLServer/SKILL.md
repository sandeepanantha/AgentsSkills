---
name: MultiTenant-DataIsolation-MSSQLServer
description: Enforce fail-closed, database-level multi-tenant data isolation in shared-schema Microsoft SQL Server with .NET Web API (controllers + Minimal APIs), EF Core, and Okta/Auth0 using mandatory tenant enforcement, encrypted tenant envelopes, a closed Data Access Layer, DbConnectionInterceptor SESSION_CONTEXT binding, and SQL Server Row-Level Security (RLS) with FILTER and BLOCK predicates.
---

# MSSQL Row-Level Security (RLS) Multi-Tenant Isolation

Use this skill whenever designing, scaffolding, auditing, or refactoring a
shared-schema multi-tenant **.NET + Microsoft SQL Server** application to
guarantee zero cross-tenant data leakage across EF Core, Dapper,
background jobs, caches, search, files, and exports. It is written for an
AI agent to scaffold and audit code — code-heavy, not just a checklist.

**Target stack:** .NET 9 / EF Core 9 (any .NET > 8 acceptable), SQL Server
edition that supports RLS / `SECURITY POLICY` (e.g. SQL Server 2022
Enterprise, Azure SQL Database, SQL Managed Instance). Greenfield
primary; brownfield must use the migration path in Step 8 — never enable
RLS on an unbackfilled table.

**Canonical type:** `Guid TenantId` everywhere. Claim → internal `Guid`
mapping lives in a DB `Tenants` table keyed by the external claim
(`org_id` / custom namespaced claim), owned by `ITenantResolver`.
Server-side lookup only; missing mapping fails closed.

## Core Security Invariants (Non-Negotiable)

1. **Separated AuthN and Tenant Resolution:** Authenticate via Okta/Auth0
   JWT first; resolve the canonical `TenantId` in a separate
   `ITenantResolver`. Never trust raw headers (`X-Tenant-Id`) or route
   parameters. The frontend switch is untrusted — backend re-checks
   membership on every switch.
2. **Mandatory Tenant on Every API Route (Fail-Closed):** Global
   `FallbackPolicy` plus an endpoint filter / `ITenantContextAccessor`
   pattern (Minimal APIs are **not** covered by `FallbackPolicy` alone)
   requires a resolved tenant by default. Non-tenant endpoints must
   explicitly opt out with `[AllowAnonymousTenant]`. Missing/invalid
   tenant → **403 Forbidden** with `ProblemDetails`, before the handler.
3. **Tamper-Proof Encrypted Tenant Envelope:** Seal `TenantId`, `UserId`,
   `CorrelationId` (tracing only — no replay binding) with
   `ITimeLimitedDataProtector`. **`TenantId` is mandatory in the
   envelope** — no `TenantId`, no access (fail-closed). Only the DAL
   unseals it — DAL unsealing is the source of truth; the interceptor
  takes the `TenantId` the DAL already unsealed and never unseals.
  Controllers and domain services pass the opaque
   `SealedTenantContext` through; they cannot instantiate or mutate raw
   tenant IDs. Production keys in Azure Key Vault (implementor decides
   local-dev fallback, rotation, time limit; fail-closed by default).
4. **Closed Data Access Layer (DAL):** `DbContext` constructors and raw
   `SqlConnection` factories are `internal` to the DAL assembly. All
   queries go through guarded DAL entry points accepting
   `SealedTenantContext`. **No stored procedures and no dynamic SQL,
   period.** Bulk insert is allowed only when scoped to a single tenant
   (all rows carry the session `TenantId`). No `EXECUTE AS`. EF/Dapper
   calls with no sealed context **throw** — never fail open.
5. **SQL Server `SESSION_CONTEXT` + RLS Filter & Block Predicates:**
   A `DbConnectionInterceptor` — the *single* place for session binding —
   sets `sp_set_session_context` on open and clears it on close
   (`sp_reset_session_context`) before returning to the pool. Every
   tenant table has a `WITH SCHEMABINDING` `SECURITY POLICY` with both
   `FILTER` (reads) and `BLOCK` (writes) predicates. EF Core global
   query filters are defence-in-depth; **RLS is authoritative**.

## Decisions Captured (from `grill.md`)

- **Membership:** DB `TenantMemberships` keyed by `sub` + `TenantId` is
  authoritative. Claims / IdP groups are hints only. Cache the claim →
  `Guid` mapping only (5 minutes); membership is re-checked on every
  switch and on writes — never served from cache there. Normal reads may
  use a short membership cache. Revocation effective on next re-check /
  expiry, fail-closed.
- **Multi-tenant users:** Yes — switch in the frontend, backend
  re-verifies on every switch.
- **Break-glass:** No cross-tenant access via the normal JWT/envelope
  flow. Separate, audited, time-limited exception only (dedicated
  service account / separate endpoint, explicit grant with expiry,
  separate audit log, no pooled tenant connection).
- **No non-JWT flows:** No service-to-service, API-key, or webhook
  tenant flows. Tenant context only via JWT resolution.
- **Envelope location:** Server-side `ITenantContextAccessor` backed by
  `AsyncLocal<SealedTenantContext>`, populated by middleware. Variants:
  sealed envelope in Redis (lookup by session id) or a server-issued
  sealed-envelope session cookie. Background jobs are internal trusted
  workers (not external users) — they do not need RLS; every operation
  must be scoped to a single tenant (envelope `TenantId` or the
  record's own `TenantId`).
- **Non-DB stores:** Tenant scoping everywhere RLS does not apply —
  cache keys include `TenantId`, search filters by `TenantId`, blob
  paths tenant-prefixed, exports filtered, logs never leak cross-tenant.
- **Deletion:** Soft-delete + RLS exclusion normally; hard purge only
  for GDPR erasure via a dedicated audited job. Backups/restores are
  cross-tenant artefacts — re-apply RLS on restore.
- **Scope:** In scope: resolution, envelope, DAL, RLS, endpoints, jobs,
  caches/search/files/exports, testing, migration, deletion. Out of
  scope: IdP provisioning, billing, tenant lifecycle (create/merge).

## Explicitly Forbidden (anti-patterns)

Header-only tenant (`X-Tenant-Id`), `IgnoreQueryFilters()`,
`DbContext` / raw `SqlConnection` outside the DAL, `EXECUTE AS`,
**stored procedures / dynamic SQL (period)**, break-glass via claim
override, and manual `sp_set_session_context` outside the interceptor.
Bulk insert is the only exception — single-tenant only. Each has a
fail-closed alternative below.

## Step-by-Step Implementation Workflow

### Step 1: Authentication & Decoupled Tenant Resolution
Configure JWT Bearer authentication validating `Authority`, `Audience`,
`ValidateIssuer`, `ValidateLifetime`, `ValidateIssuerSigningKey`.
Implement `ITenantResolver` (`templates/TenantAuthenticationAndResolution.cs`):
extract verified `sub` and tenant claim (custom namespaced claim
primary, `org_id` fallback), map to canonical `Guid` via the `Tenants`
table, verify active membership in `TenantMemberships`, re-check on
every switch. Cache the claim → `Guid` mapping only; membership is
never served from cache on a switch or write — call
`ResolveAsync(..., isSwitch: true)` on every switch (backend
re-verification; the frontend assertion is untrusted).

### Step 2: Enforce Mandatory Tenant Context on All Routes
Register a global `FallbackPolicy` requiring a resolved tenant, and an
endpoint filter (`templates/TenantEndpointFilter.cs`) for Minimal APIs
and controllers that returns **403 + `ProblemDetails`** when
`ITenantContextAccessor` is empty. Only health checks use
`[AllowAnonymousTenant]`.

### Step 3: Seal the Tenant Context
Wrap `TenantId`, `UserId`, `CorrelationId` into `SealedTenantContext`
(`templates/ProtectedTenantEnvelope.cs`) via
`IDataProtectionProvider.CreateProtector("TenantIsolation.Envelope.v1")
.ToTimeLimitedDataProtector()`. Only the DAL unseals it.

### Step 4: Lock Down the Closed Data Access Layer
Place `AppDbContext`, the interceptor, and `TenantDataAccess` in a
dedicated `*.DataAccess` assembly (`templates/ClosedDataAccessLayer.cs`).
Constructors and `SqlConnection` helpers are `internal`. Expose only
`ITenantDataAccess` entry points taking `SealedTenantContext`; no
sealed context → throw. Add an architecture test that no assembly
outside `*.DataAccess` references `SqlConnection` / `AppDbContext`.

### Step 5: Bind `SESSION_CONTEXT` via `DbConnectionInterceptor` & Apply RLS
The DAL unseals once and passes the `TenantId` to
`TenantSessionContextInterceptor` (`templates/TenantSessionContextInterceptor.cs`)
via `DbContextOptionsBuilder.AddInterceptors(...)`. The interceptor
never unseals. On open it runs
`EXEC sp_set_session_context @key = N'TenantId', @value = @tenantId, @read_only = 1;`
and on close `EXEC sp_reset_session_context @key = N'TenantId';`.
Apply the RLS policy from `templates/RlsPredicate.sql` to **every**
tenant table — `FILTER` for reads, `BLOCK` for writes. The predicate
converts `SESSION_CONTEXT('TenantId')` (`sql_variant`) to
`uniqueidentifier` and returns `false` on `NULL`/missing context.

### Step 6: EF Core Global Query Filter (defence-in-depth)
Add `HasQueryFilter(e => e.TenantId == _tenantId)` on each
tenant entity, sourced from the DAL-unsealed `TenantId`. RLS remains
authoritative if they disagree; `IgnoreQueryFilters()` is forbidden.

### Step 7: Background Jobs & Non-DB Stores
Background jobs are internal trusted workers — **no RLS /
`SESSION_CONTEXT`**. The only rule: **every operation is scoped to a
single tenant**. Queue messages carry the sealed envelope (with its
mandatory `TenantId`); workers unseal and scope every query/write to
that `TenantId` via the DAL / EF query filter (fail-closed if
missing). If a job has no envelope, it resolves `TenantId` via EF
Core from the record's own `TenantId` association.
**Every record in every table must have a `TenantId` association.**
Cache keys, search filters, blob paths, and exports are tenant-scoped
(`templates/NonDbTenantScoping.cs`); logs must not leak cross-tenant
data. Every tenant table has an `IsDeleted` flag; the RLS `FILTER`
(`templates/RlsPredicate.sql`) excludes soft-deleted rows.

### Step 8: Brownfield Migration
Add a nullable shadow `TenantId`, backfill from the source of truth,
dual-write until backfill completes, then make it non-nullable and
enable RLS last (no downtime, rollback flag). See
`templates/BrownfieldMigration.sql`.

### Step 9: Testing & Observability
Unit tests for the interceptor + predicate, two-tenant integration
tests, architecture tests that no assembly outside `*.DataAccess`
references `SqlConnection` / `AppDbContext`
(`templates/DalArchitectureTests.cs`), tests (A sees only A, B only B), negative tests (missing context →
throw / 403, cross-tenant update blocked), and metrics/logging for
RLS denials. "Done" = those tests pass and denial metrics are emitted.

## Deliverables

`templates/TenantAuthenticationAndResolution.cs`,
`templates/ProtectedTenantEnvelope.cs`,
`templates/ClosedDataAccessLayer.cs`,
`templates/TenantSessionContextInterceptor.cs`,
`templates/TenantEndpointFilter.cs`,
`templates/RlsPredicate.sql`, `templates/TenantIsolationTests.cs`,
`templates/TenantResolutionMiddleware.cs`,
`templates/KeyVaultDataProtection.cs`, `templates/NonDbTenantScoping.cs`,
`templates/BrownfieldMigration.sql`, `templates/BreakGlass.cs`,
`templates/DalArchitectureTests.cs`.
