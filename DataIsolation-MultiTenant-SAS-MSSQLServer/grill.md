# Grill — Questions to Make the MSSQL RLS Tenant Isolation Skill Comprehensive

Answer these questions (in any order, with numbers). Say **"you decide"** for any question and a defensible default will be used. Don't finalize the skill until these are answered.

> **Status:** 1–30 answered (8, 9, 11 mapping, 13, 23, 24, 25, 26, 29, 30 decided by default; 10: no; 15: implementor, default Key Vault; 17: suggested default; 18: decided). All grill questions answered — ready to finalize `SKILL.md`.

---

## Audit first — this skill is not comprehensive yet

`SKILL.md` is **45 lines, truncated mid-Step 5**, and references 4 template files that don't exist:

- `templates/TenantAuthenticationAndResolution.cs`
- `templates/ProtectedTenantEnvelope.cs`
- `templates/ClosedDataAccessLayer.cs`
- `templates/TenantSessionContextInterceptor.cs`

It also has gaps and potential traps that should not be guessed at.

---

## Answers Captured

### Answered — Section 1 (1–6)

1. **.NET / EF Core / SQL Server:** .NET > 8 (default: .NET 9 / EF Core 9). SQL Server: whichever version supports RLS — no specific version pinned (e.g. SQL Server 2022 Enterprise / Azure SQL Database / SQL Managed Instance, provided RLS is enabled).
2. **RLS available:** Yes — any SQL Server version that supports RLS / `SECURITY POLICY` is acceptable.
3. **Greenfield / brownfield:** Greenfield primary, retroactively for brownfield — skill must include a migration path for existing tables/code, not greenfield-only scaffolding.
4. **Tenant claim:** JWT custom claim or `org_id` — custom namespaced claim primary, `org_id` fallback (still ambiguous; default applied).
5. **API style:** Both Minimal APIs and Controllers — `FallbackPolicy` alone insufficient; endpoint filter / `ITenantContextAccessor` pattern needed for Minimal APIs too.
6. **Audience:** AI agent to scaffold/audit code — code-heavy, not just a human checklist.

7. **One user, many tenants / switch:** Yes — a user can belong to multiple tenants and switch. Switch happens in the frontend. Re-check membership on every switch (backend re-verification; frontend assertion is untrusted).

8. **Membership source of truth (you decide — default):** DB table `TenantMemberships` keyed by `sub` + `TenantId` is authoritative. Claims / Okta/Auth0 groups are hints only — never trusted blindly. **Two layers:** cache the claim → `Guid` mapping only (5 minutes); membership is re-checked on every tenant switch and on writes — never served from cache there. Normal reads may use a short membership cache (5 minutes, configurable). Revocation takes effect on next re-check / cache expiry, fail-closed (no access until re-verified). Mid-session revocation is not instantly enforced for cached reads, but is enforced on switch and on writes.

9. **Super-admin / support / break-glass (you decide — default):** No legitimate cross-tenant access via normal JWT / tenant envelope flow — invariant 5 forbids it. Break-glass is a separate, audited, time-limited exception only: dedicated service account / separate endpoint, explicit grant with expiry, separate audit log, and no pooled tenant connection. Never a `[AllowAnonymousTenant]` or claim override in app code.

10. **Service-to-service / API keys / webhooks:** No — no service-to-service, API-key, or webhook tenant flows in scope. Tenant context only via JWT-authenticated resolution.

11. **Canonical `TenantId` type:** `Guid` everywhere. Claim → `Guid` mapping (you decide — default): stored in DB in a `Tenants` table keyed by the external claim value (`org_id` / custom namespaced claim), owned by the backend `ITenantResolver`. Lookup is server-side only (never frontend-trusted, never hardcoded); missing mapping fails closed.

12. **Fail-closed — API:** `403 Forbidden` with an API `ProblemDetails` response on missing / invalid tenant context. **DAL (EF/Dapper with no sealed context):** throw — fail-closed, never fail open (never run a query without a sealed tenant binding).

13. **Where does `SealedTenantContext` live (you decide — default, plus user-suggested variants):** Server-side only, via `ITenantContextAccessor` backed by `AsyncLocal<SealedTenantContext>`, populated by middleware after tenant resolution (not a client-supplied raw header — untrusted). **TenantId is mandatory in the envelope** — an envelope with no `TenantId` is invalid and fails closed. Background jobs carry the sealed envelope in the queue message payload and re-resolve/unseal on dequeue (internal trusted workers — no RLS, only single-tenant scoping per operation). Variants recorded: (a) store the sealed envelope in Redis for large / scaled apps (server-side lookup by session id), or (b) issue a sealed-envelope session cookie post-auth (server-issued, tamper-proof; never a client-supplied raw `TenantId`).

14. **Who unseals it, and where:** Only the DAL — DAL unsealing is the source of truth. The DAL unseals once and passes the `TenantId` to the `DbConnectionInterceptor` and `AppDbContext`; the interceptor never unseals. Controllers / domain services receive only the opaque `SealedTenantContext` and pass it through; they cannot unseal it or instantiate/mutate raw tenant IDs.

15. **Key management:** Leave to implementor. Default: production `IDataProtection` keys in Azure Key Vault. Local dev fallback, rotation interval, time-limited envelope duration, and expired-envelope handling are implementor decisions (fail-closed by default).

16. **CorrelationId purpose:** Tracing only (`TraceId`). No replay binding — envelope is not bound to a specific request/session to prevent replay; replay is not treated as a threat here.

17. **Pooled connections — `DbConnectionInterceptor` pattern (not ad-hoc manual set/clear):** Use `DbConnectionInterceptor` as the single place for session binding. The DAL unseals once and passes the `TenantId` to the interceptor; the interceptor binds it and never unseals. `ConnectionOpened` / `ConnectionOpenedAsync` sets `sp_set_session_context @key = N'TenantId', @read_only = 1`, and `ConnectionClosed` clears it (`EXEC sp_reset_session_context @key = N'TenantId'`) before returning to pool. No manual setting/clearing in DAL code or raw SQL outside the interceptor. Never rely on the pooled connection retaining the previous tenant; a borrower with no sealed context must see no tenant (fail-closed). This is the single biggest hole in the original Step 5 — clearing on close is mandatory.

18. **RLS function design (you decide — default):** The function knows the tenant via `SESSION_CONTEXT('TenantId')`, set by the `DbConnectionInterceptor` on connection open from the unsealed `SealedTenantContext` (not from login, header, or claim directly). Predicate converts the `sql_variant` value to `uniqueidentifier` and compares it to the row's `TenantId`. `NULL` / missing context returns `false` (fail-closed). Applied to **every** tenant table, not views only.

19. **Filter vs Block:** All operations are scoped at tenant level — no cross-tenant queries or updates. Both `FILTER` (reads) and `BLOCK` (writes) predicates are required. Writes must match the session `TenantId` (an `UPDATE` changing `TenantId` or an `INSERT` with another tenant's ID is blocked). **No stored procedures and no dynamic SQL, period.** Bulk insert is allowed only when scoped to a single tenant (all rows carry the session `TenantId`), through the DAL with session context set.

20. **EF Core global query filter:** Both — EF Core global query filter as defence-in-depth, plus SQL Server RLS. RLS is authoritative when they disagree (database-level enforcement wins; EF filter never overrides RLS).

21. **Stored procedures & dynamic SQL:** No stored procedures and no dynamic SQL, period. All data access is parameterized queries via EF Core / Dapper through the DAL with `SESSION_CONTEXT` set. No `EXECUTE AS`. Bulk insert is allowed only when scoped to a single tenant (all rows carry the session `TenantId`).

22. **Background jobs / workers:** Background jobs are internal, trusted workers — not external users. They trust the data in the tables and **do not need RLS / `SESSION_CONTEXT`**. The only rule: **every operation they do must be scoped to a single tenant**. `TenantId` comes from the sealed envelope in the queue message (with its mandatory `TenantId`) or, if there is no envelope, from the record's own `TenantId` association via EF Core (fail-closed if missing). The worker then scopes every query/write to that single `TenantId` via the DAL / EF query filter. **Every record in every table must have a `TenantId` association.**

23. **Caching / search / files / exports (you decide — default):** Cover them, not DB-only. Tenant scoping is required everywhere RLS does not apply: cache keys include `TenantId` (Redis / in-memory), search queries filter by `TenantId` (Elasticsearch), blob storage paths are tenant-prefixed, CSV exports are filtered to the resolved tenant, and logs/telemetry must not leak cross-tenant data. Fail-closed: no tenant context = no access.

24. **Tenant deletion / archival / GDPR erasure (you decide — default):** Soft-delete + RLS exclusion for normal tenant deletion (row is filtered out, data retained for audit / restore). Hard purge only on GDPR erasure request, via a dedicated audited job (not via normal DAL). Backups / restores are treated as cross-tenant artefacts: restoring a backup must re-apply RLS and never expose other tenants' rows.

25. **Testing & observability (you decide — default):** Unit tests for the interceptor + predicate, integration tests with two tenants (A sees only A, B sees only B), negative tests (missing context → throw / `403`, cross-tenant update blocked), and metrics/logging for RLS denials. "Done" = two-tenant integration tests pass, fail-closed negatives pass, and RLS denial metrics are emitted.

26. **Brownfield migration (you decide — default):** Add a nullable shadow `TenantId` column, backfill it from the source of truth (membership / owner), dual-write on all paths until backfill is complete, then make it non-nullable and enable RLS last. No downtime: RLS is enabled only after backfill verification, with a rollback flag.

27. **Deliverables:** Full templates — code blocks + `templates/` files (interceptor, envelope, DAL, RLS SQL, endpoint filter, and tests), not just a step-by-step checklist.

28. **Feared failure scenario:** Both — silent cross-tenant leak *and* false-positive block that breaks everything. The skill must prevent both: fail-closed (missing context = no access, never fail open), two-tenant integration tests, and metrics/logging for RLS denials so a false-positive block is visible, not silent.

29. **Explicit forbiddens (you decide — default):** Header-only tenant (`X-Tenant-Id`), `IgnoreQueryFilters()`, `DbContext` / raw `SqlConnection` outside the DAL, `EXECUTE AS`, stored procedures / dynamic SQL, and break-glass via claim override. The skill must call these out as anti-patterns with a fail-closed alternative.

30. **Scope boundary (you decide — default):** In scope: tenant resolution, sealed envelope, DAL, RLS, endpoint enforcement, background jobs, caching/search/files/exports scoping, testing, brownfield migration, deletion/erasure. Out of scope: identity provider provisioning (Okta/Auth0 tenant creation), billing, and tenant lifecycle (create/merge) — those are owned by the identity provider / platform team, not this skill.

### Pending

All 30 answered.

---

## 1. Target environment — need facts, not assumptions

1. **.NET / EF Core / SQL Server versions?** e.g. .NET 8 or 9, EF Core 8/9, SQL Server 2022 / Azure SQL Database / SQL Managed Instance?
2. **Is RLS even available on your edition?** RLS / `SECURITY POLICY` is Enterprise-only in on-prem SQL Server. If you're on Standard / Azure SQL, the whole Step 5 needs rethinking. Confirm.
3. **Greenfield or existing codebase?** If existing, what data-access today: EF Core only, Dapper, raw SQL, stored procs, Mongo/Redis caches, background workers?
4. **Okta or Auth0 — pick one primary.** The skill says both. Which claim carries the tenant? `org_id`, custom namespaced claim (`https://example.com/tenant_id`), or a DB membership lookup keyed on `sub`?
5. **API style:** ASP.NET Core controllers, Minimal APIs, or both? `FallbackPolicy` alone does **not** cover Minimal APIs — do you want an endpoint filter / `ITenantContextAccessor` pattern there too?
6. **Audience:** Is this skill for an AI agent to scaffold/audit code, or a human dev checklist? How much code should live in the skill itself vs. `templates/`?

## 2. Tenant / auth model — the current draft dodges the hard parts

7. **One user, many tenants?** Can a user belong to multiple tenants and *switch*? If yes, where does the switch happen — claim, header, route, or server-side session? What stops them switching to a tenant they left?
8. **Membership source of truth?** DB table (`TenantMemberships`), Okta/Auth0 groups, or a claim trusted blindly? What cache TTL / revocation lag is acceptable? What happens if membership is revoked mid-session?
9. **Super-admin / support / break-glass:** Is there *any* legitimate cross-tenant access? If yes, is it audited, time-limited, and logged separately — or does invariant 5 forbid it entirely? A skill that says "never" but has no exception model will be bypassed in practice.
10. **Service-to-service / API keys / webhooks:** No JWT `sub` there. How do they get a tenant context? Signed webhook payload, API key → tenant mapping, or `[AllowAnonymousTenant]` + separate verification?
11. **Canonical `TenantId` type:** `Guid` everywhere, or string? Where is the claim → internal `Guid` mapping stored, and who owns it?
12. **What does "fail-closed" mean on missing context — `401` or `403`?** And for EF/Dapper calls with no sealed context, should it throw, return empty, or fail the connection open?

## 3. The envelope — currently underspecified

13. **Where does `SealedTenantContext` live?** `HttpContext.Items`, a header/cookie, an in-memory accessor? How is it passed to background jobs that have no `HttpContext`?
14. **Who unseals it, and where?** Only the DAL? If controllers/services can unseal it, invariant 3 ("application code cannot instantiate or mutate raw tenant IDs") is meaningless. State the rule.
15. **Key management:** `IDataProtection` keys in Key Vault / local dev? Rotation? What is the time limit — minutes, hours? What happens on expired envelope mid-request?
16. **What is `CorrelationId` for?** Tracing only, or does it bind the envelope to a specific request/session to prevent replay? Is replay even a threat here?

## 4. Data access & RLS — where real leakage happens

17. **Pooled connections:** `sp_set_session_context` survives connection pooling. Does your interceptor **reset/clear** it on close/reopen, or does tenant context leak to the next borrower of the pooled connection? This is the single biggest hole in Step 5 as written.
18. **RLS function design:** Predicate function signature — `SESSION_USER()` vs `original_login()`, `CONVERT` of the `sql_variant` value to `Guid`/`uniqueidentifier`, handling of `NULL`/missing context (must return `false`, fail-closed). Which tables get policies — every tenant table, or views only?
19. **Filter vs Block:** Confirm you want both `FILTER` (reads) and `BLOCK` (writes) predicates, and what stops an `UPDATE` that changes `TenantId` itself, or an `INSERT` with another tenant's ID via stored proc / bulk insert / dynamic SQL.
20. **EF Core global query filter:** Second defence-in-depth layer, or forbidden (RLS-only)? If both, which one is authoritative when they disagree?
21. **Stored procedures & dynamic SQL:** Allowed, but only through DAL + `SESSION_CONTEXT`? `EXECUTE AS`? Dynamic SQL bypasses RLS unless the predicate function is in scope — how do you handle it?
22. **Background jobs / workers:** No HTTP request. Do jobs re-resolve tenant from a sealed envelope in the queue message, or do they run with a dedicated service account + explicit tenant parameter? Hangfire, Azure Functions, plain `BackgroundService`?
23. **Caching / search / files / exports:** Redis, in-memory caches, Elasticsearch, blob storage, CSV exports, logs/telemetry — none of these have RLS. Does the skill cover them, or only the DB?

## 5. Lifecycle, testing, and acceptance

24. **Tenant deletion / archival / GDPR erasure:** Hard delete, soft-delete + RLS exclusion, or separate backup? What about backups/restores containing other tenants' rows?
25. **Adversarial tests:** Do you want the skill to require tests that *attempt* cross-tenant reads/writes, tampered envelopes, missing context, and pooled-connection reuse — and expect them to fail closed?
26. **Migration / rollout:** Existing tables without `TenantId` / policies? Idempotent SQL scripts, rollback plan, and a rollout checklist — in the skill, or a separate runbook?
27. **Observability:** Audit logging of tenant access, alerting on RLS denials, and support tooling — required, or out of scope?

## 6. Deliverables

28. **Templates:** Should I write all 4 referenced templates, plus the missing RLS SQL (`CREATE FUNCTION`, `SECURITY POLICY`, `FILTER`/`BLOCK`), plus architecture tests? Or keep `SKILL.md` as guidance only and mark templates as TODO?
29. **Length / format:** Single `SKILL.md` only, or a folder with `templates/`, `examples/`, `tests/`, and `sql/`? Any existing conventions in your repo I should match?
30. **What would make this skill fail in your opinion?** Name the one scenario you most fear — e.g. pooled-connection leak, support bypass, stale membership, webhook spoofing.
