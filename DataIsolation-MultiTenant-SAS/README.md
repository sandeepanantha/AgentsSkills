# MultiTenant-DataIsolation-MSSQLServer

Enforce fail-closed, database-level multi-tenant data isolation in
shared-schema Microsoft SQL Server with .NET Web API (controllers +
Minimal APIs), EF Core, and Okta/Auth0.

## Files

- **`SKILL.md`** — the skill. Start here: invariants, steps, decisions,
  and anti-patterns.
- **`grill.md`** — the 30 grill questions and the decisions captured
  from them. The source of truth for *why* each rule exists.
- **`templates/`** — ready-to-adapt code: sealed envelope, DAL,
  `DbConnectionInterceptor`, RLS SQL, middleware, endpoint filter,
  background jobs, non-DB scoping, brownfield migration, break-glass,
  Key Vault, and tests.

## Key ideas

- `Guid TenantId` everywhere; claim → `Guid` mapping in a DB `Tenants`
  table, owned by `ITenantResolver`.
- Sealed, time-limited tenant envelope — `TenantId` mandatory; only
  the DAL unseals it (source of truth).
- Single-pool `DbConnectionInterceptor` binds `SESSION_CONTEXT` on
  open and clears it on close.
- SQL Server RLS: `FILTER` (reads) + `BLOCK` (writes) on every tenant
  table, plus EF Core global query filters (RLS is authoritative).
- Fail-closed everywhere: API 403 + `ProblemDetails`, DAL throws,
  missing context = no access. No stored procedures, no dynamic SQL,
  no `EXECUTE AS`, no header-only tenant.

## Status

All 30 grill questions answered. `SKILL.md` and `templates/` are
finalized from those decisions.
