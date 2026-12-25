---
name: kubernetes-zero-downtime-pr-decomposer
description: >-
  For .NET (C#) projects using EF Core and Liquibase in a single repo, with Helm only, decompose
  breaking changes on a branch into zero-downtime stacked PRs (Expand → Migrate → Contract) for
  Kubernetes rolling deployments. Any EF-supported relational database
  is in scope. Use when a change would break N-1 pods during a rolling upgrade: dropped/renamed
  column, new NOT NULL without a default, removed/renamed DTO field or API endpoint, changed field
  type, added required request field, tightened unique/check/FK constraint, changed cache or queue
  payload shape, or removed/changed config. Detect breaking changes from entity definitions (EF Core
  entities and their Liquibase changesets), not from generic SQL or diff alone. Do not use for purely
  additive changes, single-instance deployments, non-.NET stacks, other ORMs or migration frameworks,
  non-Helm deployments (Kustomize, plain manifests, Terraform), monorepos, multi-repo / cross-repo
  changes, or changes that cannot be made backwards-compatible.
---

# Kubernetes Zero-Downtime PR Decomposer

**Scope:** .NET (C#) only, using EF Core and Liquibase only, in a
single repo, with Helm only by design — no monorepo, no multi-repo
or cross-repo changes, no Kustomize, plain manifests, or Terraform,
and no other languages, ORMs, or migration frameworks. Any relational
database is in scope so long as the EF Core provider and Liquibase both
support it — identify the provider from the repo (the EF Core provider
package / `DbContext` configuration and the Liquibase `database
product`) and use only provider-supported features; do not assume
PostgreSQL, SQL Server, MySQL, or SQLite, and do not use
database-specific syntax unless the repo's provider supports it.
Detection is entity-driven, with entities as the source of truth: start
from changed entity definitions (EF Core entity classes, `DbSet` /
`OnModelCreating` mappings) and their Liquibase changesets, then verify
against the diff and consumers. If an entity definition and its
Liquibase changeset disagree, escalate — do not decompose from either
alone. If the change spans multiple repos or packages, escalate — do
not decompose from one repo alone. Do not apply this skill to non-.NET
stacks, other ORMs or migration frameworks, or non-entity changes without first
confirming the scope still fits.

Use this skill when a branch contains a breaking change that would break
`N-1` pods during a Kubernetes rolling upgrade. The goal is stacked PRs,
merged and deployed in order, so old and new shapes coexist until every
`N-1` pod is gone:

1. **Expand** — additive only (new nullable columns/fields, dual-writes,
   dual-reads). Old code must keep working against the new schema.
2. **Migrate & Switch** — backfill data, switch reads behind a feature
   flag, keep dual-writes until all `N-1` pods are gone.
3. **Contract** — remove dual-writes, drop legacy columns/fields, enforce
   `NOT NULL`. Irreversible: only after verified zero old-shape writes.

Default is three phases. Do not force three when it is wrong:

- **Two phases** are fine only when old field removal is
  internal-only and there is no external contract — e.g. a DTO
  field removal with no stored data, all consumers in the same
  repo/stack, and no external/third-party clients or persisted
  payloads carrying the old shape. Otherwise three phases are
  required — Migrate is the consumer-migration phase. State why
  two phases are safe when you skip Migrate.
- **Four phases** are justified when backfill is large/risky enough to be
  its own phase (add `Backfill` between Expand and Migrate), or when a
  rename + type change need separate dual-write windows.
- **No decomposition** when the change is purely additive, or when no
  backwards-compatible path exists (lossy conversion, key rotation,
  incompatible serialization). Stop and escalate instead of inventing
  phases.

Never merge Migrate before Expand is *deployed and verified* (merged ≠
deployed), and never merge Contract before all `N-1` pods are gone and
zero old-shape writes are observed.

## Principles

- **Code rollout and data rollout are separate.** A migration can be
  applied before code is deployed (Expand), but code must stop using the
  old shape before a drop (Contract).
- **The feature flag is the switch, not the merge.** Migrate must be
  reversible by flipping a flag, not only by redeploying old code.
  Old code must be able to read data written by new code, and vice versa.
- **Feature flags are runtime config, not image config.** Prefer an env
  var set via the Helm chart (`values.yaml` / environment override) over
  baking it into a `Dockerfile` `ENV` or image tag. A flag flip is a
  `helm upgrade` / values change that rolls pods; env vars are immutable
  for a running pod, so flipping requires a rollout, not a live change.
- **Old shape is the source of truth until Migrate.** During Expand,
  new columns are derived. During Migrate, dual-writes keep both in sync.
  Divergence between old and new writes is a failure — detect it from
  the code: every write path must dual-write, and a path writing only
  the old shape or only the new shape is divergence. No runtime
  reconciliation job, checksums, or sampling is required. Beyond the
  code, ensuring all pods are on the same page (same flag/version)
  is the devs' responsibility, not the skill's guarantee.
- **Irreversible steps need a backup first.** Contract drops data.
  Dump/backup before dropping, with a restore plan.
- **Do not assume.** Look at the diff, grep for consumers, and verify
  the plan against the actual repo. No external tool is authoritative.
- **Verification is entirely human and manual.** The agent does not
  collect evidence, check rollout status, or verify that pods are
  updated or gone. A human manually confirms deployment and `N-1`
  pods before the next phase merges. No automation.

## Workflow

1. **Inspect the diff and context.** Determine the base (default `main`;
   if ambiguous, use the merge-base of the current branch and ask).
   Run `git diff <base>...HEAD` (three dots = since divergence; use
   `base..HEAD` only if you specifically want commits reachable from
   HEAD). Read changed files. Check for uncommitted changes and
   pre-existing stacked branches. Identify the service, repo, DB,
   and migration framework involved — identify the EF Core provider
   and relational database (and Liquibase `database product`), with
   no assumption about which relational database it is. Identify the deployment mechanism
   too — for Helm, the chart, `values.yaml` / environment overrides, and
   the template that renders the container `env` (e.g.
   `templates/deployment.yaml`). First read the repo's instructions
   and architecture docs before decomposing — see
   [Repo discovery](#repo-discovery).
2. **Detect breaking changes.** See catalogue below. For each finding
   record file, line, why `N-1` pods break, and confidence. Search
   *beyond* the diff for consumers: grep for the old field/column/query,
   raw SQL, stored procs, views, triggers, ETL/BI, generated clients,
   cache keys, queue topics, and docs. If no breaking changes are
   found, say so and stop — do not invent phases.
3. **Decompose.** Group findings into independent decompositions when
   they are independent (e.g. two unrelated column drops). Order coupled
   changes (rename before type change, index before drop). Decide for
   each group: phase count, data mapping (defaults, lossy conversions),
   flag name, its Helm values key and default, dual-write strategy,
   and cache/queue versioning. One phase PR in the single repo
   covers every affected file needed for that phase — do not split
   a coupled change across PRs or leave a dependent consumer for
   a later phase.
4. **Tailor tests per phase.** See [Test tailoring](#test-tailoring).
5. **Present the plan as a dry run first.** Do not create branches,
   push, or open PRs without explicit confirmation.
6. **Execute only on confirmation.** Create the stacked branch chain
   (see below), split commits by phase, open stacked PRs in order.
7. **Verify per phase (human, manual).** Each phase must pass its own
   CI, and the next phase must not be merged until a human manually
   verifies the previous one is deployed and all pods are updated,
   and its migration is present in the history table
   (`DATABASECHANGELOG` for Liquibase, `__EFCoreHistory` for EF
   Core). The agent does not collect evidence or verify rollout
   status. A phase's tests are only correct for that phase.

## Repo discovery

Single repo only — no monorepo, no multi-repo or cross-repo changes.
Use one stacked branch chain (see Execution) and one PR per phase
covering all affected files in the repo. If the change spans
multiple repos or packages, escalate — do not decompose from one
repo alone.

Discovery, in order:

- **Instructions and architecture docs first:** `AGENTS.md`,
  `CLAUDE.md`, `README.md`, `docs/architecture.md`, `ARCH.md`,
  `docs/arch/*.md`. They define service boundaries, deployment
  topology, and shared schemas.
- **Manifests and imports:** the repo's manifest files and import
  graph — authoritative for what actually depends on what.
- **Code search:** grep for consumers of the changed shape (see
  detection below).

Treat architecture/instruction files as claims, not proof: verify
them against manifests and imports, and flag drift. If a doc says a
module is independent but an import says otherwise, trust the
import and escalate. Do not deploy a consumer before its producer's
Expand is deployed and verified.

## Breaking change detection

Detect from entities first, with entities as the source of truth.
Changed entity definitions are the primary signal: EF Core entity
classes, `DbSet` registrations, `OnModelCreating` / fluent
configuration (column name, type, `nullable`, default, key, FK,
unique/check constraints), and the corresponding Liquibase
changesets. Map each entity change to the persisted shape it
produces, then verify with the diff, generated EF Core migrations,
and consumers — do not treat raw SQL or a diff hunk alone as
authoritative. If the entity and the Liquibase changeset disagree
on the persisted shape, escalate — do not decompose from either
shape alone.

Flag anything that breaks `N-1` pods. Note that some signals are only
breaking in context — verify whether the old shape is still read/written.

| Area | Breaking signals |
|---|---|
| EF Core entities / Liquibase | Entity property removed/renamed, column type changed, `nullable: false` without a default, key/FK/unique/check tightened, `DropColumn`/`DropTable`/`RenameColumn`/`AlterColumn`, `AddColumn` with `nullable: false` and no default, changeset that fails on existing data |
| API / DTO / OpenAPI (C#) | Removed or renamed properties/fields/endpoints, changed field types, added required request field, changed defaults, changed status/error codes, changed serialization (case, dates) |
| Messaging / queues (C#) | Changed message shape, added required field, changed field types or serialization. Persisted messages in queues must be consumable by new pods. |
| Cache / serialization | Changed cache key format or stored JSON shape, changed TTL semantics, versioned payloads without a version field |
| Config / env / flags | Removed env var or config key, changed semantics, flag flip that changes behaviour for old pods |
| Helm chart / deployment config | Removed/renamed `values.yaml` key or template `env` entry, changed default, flag flipped in `values-<env>.yaml` / `--set`, flag state encoded in image tag |
| Dependencies | Major upgrade dropping support for an API, serialization, or migration behaviour |

Additive changes that look safe but are not: adding a `NOT NULL` column
without a default breaks old `INSERT`s; adding a required request field
breaks old clients. Adding a nullable column *with* a default is safe.

## Phase semantics

| Phase | Rule |
|---|---|
| **Expand** | Additive only: new nullable columns/fields, dual-writes, dual-reads with fallback to old shape, old readers intact. Tests must pass against **both** the old and new shapes. Never assert the legacy shape is gone. Deploy migration first, then code. Add an env-var flag to the Helm chart with default `"false"`; do not bake it into the image. |
| **Migrate & Switch** | Backfill existing data, switch reads behind a feature flag, keep dual-writes until all `N-1` pods are gone. Gate old-shape-only assertions; do not delete them. Flag rollback must restore old reads. Flip the flag per environment via Helm values / `helm upgrade --set` (rolling restart). |
| **Contract** | Remove dual-writes and drop legacy columns/fields. Update old-shape tests to the new shape, delete obsolete old-shape tests, assert removal / `NOT NULL`. Only after backup and zero-old-write verification. Remove the legacy fallback; remove the flag from the Helm chart if it no longer gates anything. |

### Phase gating: migration history (EF Core and Liquibase)

Phase 2 (Migrate) may only happen when Phase 1 (Expand) has
succeeded. Success is not "PR merged" — it is the Expand
migration recorded in the migration history table, plus a human
manually verifying that all pods are updated. The agent does not
collect evidence or verify; the human checks the history table
manually before the next phase is merged or deployed.

- **Liquibase:** the history table is `DATABASECHANGELOG` (default;
  check the configured `changeLogTable` if customised). Expand
  changesets must have distinct, stable IDs. Phase 2 changesets
  must validate this evidence themselves: add a `precondition` to
  each Phase 2 changeset whose `checkSql` counts the Phase 1
  changeset IDs in `DATABASECHANGELOG`. If the count does not
  match the expected number of Phase 1 changesets, the
  precondition must error and Liquibase must stop — do not run
  Phase 2. The human also checks the history table manually
  before merging, but the precondition is the enforcement inside
  Phase 2.
- **EF Core:** the history table is `__EFCoreHistory` by default
  (customisable via `MigrationsHistoryTable`). It records
  `MigrationId` and `ProductVersion`. The Phase 1 migration must
  have a distinct `MigrationId`. Phase 2's migration `Up()` must
  validate this evidence before applying any change: query
  `__EFCoreHistory` for the Phase 1 `MigrationId` and throw a
  migration error if it is absent. EF Core has no native
  precondition, so this explicit guard is the enforcement inside
  Phase 2. The human also checks the history table manually
  before deploying Phase 2.

The same rule applies forward: Contract may only happen when
Migrate has succeeded (its migration in the history table and
pods updated), in addition to the Contract gate below. Phase 2
deployed and not rolled back is necessary evidence that Migrate
ran, but it is not evidence that old-shape writes have stopped —
zero old-shape writes is manual verification by a human, not
inferred from the history table.

### Feature flags via Helm chart (env vars)

Helm only by design, for now. The canonical shape is
`env: FEATURE_X: "false"` flipped with
`helm upgrade --set env.FEATURE_X="true"` — do not generalize to
Kustomize, plain manifests, Terraform, or Helm list / `extraEnv` /
`envFrom` variants. If a chart uses a non-canonical Helm structure,
escalate — do not invent a flag mechanism for it.

Prefer a plain env var rendered from Helm values — non-invasive, no new
flag service, per-environment control. This is runtime config, not
baked into the image.

- **Chart discovery:** find the chart(s) for each affected service
  (`values.yaml`, `values-<env>.yaml`, `templates/deployment.yaml`,
  `helmfile` / `--set` overrides). A flip in one chart does not cover
  another service — gate per chart.
- **Value shape:** Helm env values are strings. Use `"true"` /
  `"false"` (quoted), never a bare boolean. Parsing is based on
  language — do not prescribe a JS-centric `=== "true"` check. In
  C#, parse the string strictly with `bool.TryParse(value, out var
  enabled)` or `string.Equals(value, "true",
  StringComparison.OrdinalIgnoreCase)` — only an explicit `true`
  enables the flag, and missing or unparseable values default to
  `false`. Fall back to the legacy var only in Expand.
- **Expand:** add the key to the chart's default `values.yaml`
  (`env: FEATURE_X: "false"`) and render it as `env: - name:
  FEATURE_X` in the deployment template. Keep the image flag-free:
  no `ENV FEATURE_X` in `Dockerfile`, no flag in the image tag.
- **Migrate:** flip per environment — `values-<env>.yaml` or
  `helm upgrade --set env.FEATURE_X="true"` — after Expand is
  deployed and pods updated. Env is immutable, so flipping rolls
  pods; keep dual-read/dual-write until all `N-1` pods are gone.
  Alert on legacy var usage.
- **Contract:** once zero old-shape writes / legacy usage is verified,
  remove the legacy fallback and, if the flag no longer gates
  anything, remove `FEATURE_X` from the chart and hardcode the new
  behaviour. Do not remove the chart entry before `N-1` pods are gone.
- **Tests:** gate old-shape tests with the same env/flag check,
  setting `FEATURE_X` directly in the test environment — do not
  `helm upgrade` for tests.
- **Not a secret:** a boolean flag is not sensitive; keep it as plain
  env, not in a `Secret` / `valueFrom`.

### Dual-write rules (Expand and Migrate)

- Detect divergence from the code: inspect every write path and
  require it to write both shapes in the same transaction / handler
  when possible. A writer that writes only the old shape or only the
  new shape is divergence — stop and escalate; do not assume a
  reconciliation job will catch it at runtime. No reconciliation
  job, checksums, or sampling is prescribed.
- If a dual-write cannot be atomic (e.g. distributed
  producers/consumers), use an outbox / compensating write with
  idempotency keys — a half-write (old succeeds, new fails) creates
  divergence. Ordering, idempotency scope, and retry policy for
  that outbox are the devs' responsibility; the skill does not
  guarantee them.
- Ensuring all pods are on the same page — rolled out with the same
  flag/version — is likewise the devs' responsibility. Keep
  dual-writes until all `N-1` pods are gone, but do not treat the
  flag being flipped in values as proof every pod has picked it up.
- New column is derived; old shape remains the source of truth until
  Migrate. Reads must fall back: read the new column, fall back to the
  old column when the new value is `NULL`/missing.
- Version cache keys and queue payloads in Expand (e.g. `v2:` prefix)
  so old and new pods do not corrupt each other's entries.
- Regenerate clients (OpenAPI, generated C# clients) in Expand, before downstream
  services deploy against them.
- Dual-writes double write load — check performance on hot paths.

### Table rename with FKs

A FK target cannot be a view, so a parent-table rename needs a shadow
table, not a rename or a view. Distinguish parent (referenced) from
child (has FKs):

- **Child rename:** create the new table with the same outgoing FKs,
  dual-write both tables, backfill, switch reads, drop the old.
- **Parent rename:** create a shadow table with the same PK, unique
  indexes, and outgoing FKs. Dual-write both tables in the same
  transaction with the **same explicit id** — never let each table
  auto-generate its own sequence, or the IDs diverge. Backfill first,
  then add a second FK on referencing tables pointing to the new
  table using a provider-supported non-enforcing / deferred FK where
  the provider supports one; if the provider enforces FKs immediately,
  gate referencing inserts until the backfill is complete, then add
  the FK. Both FKs enforce inserts, so
  the parent row must be present in both tables before a referencing
  insert — roll out the parent service first, backfill, *then* enable
  the new FK on referencing tables. A child insert racing ahead of a
  parent dual-write fails the new FK; that ordering is a gate, not a
  bug to retry around.
- **Cascade:** never put `ON DELETE CASCADE` on both FKs during
  transition — deleting from one parent can cascade-delete children
  the other FK still expects. Use `RESTRICT` / `NO ACTION` on both
  during Expand/Migrate, dual-delete both parent rows in one
  transaction, and only restore the final cascade behaviour in
  Contract, after the old FK and table are dropped.
- **Contract:** drop the old FKs from all referencing tables, then
  drop the old table. Verify FK integrity on the new table (no
  orphans) before dropping.

### Dropping a table (no replacement)

Distinct from a rename (which has a successor table). A drop with no
replacement is data deletion — treat it as lossy until proven otherwise.

- **Expand:** decide the successor first — archive table, external
  store, or verified no longer needed. Export/archive data in batches
  and verify counts; do not just `DROP`. Stop new writes to the old
  table behind a flag, and switch reads to the archive/new source
  behind a flag (dual-read fallback to the old table until Migrate).
  Audit every dependent object: FKs referencing the table, views,
  stored procs, triggers, jobs, ETL/BI, and raw SQL — a drop fails
  or breaks them silently if missed.
- **Migrate:** switch all reads to the archive/new source, verify
  zero reads *and* writes to the old table over a soak window, and
  drop dependent FKs/views/procs in the same phase. Flag rollback
  restores reads from the old table only if it still exists.
- **Contract:** backup/dump the table first with a restore plan,
  verify zero reads and writes and dependent objects removed, then
  drop the table, its identity generators / sequences (where the
  provider uses them), and grants. Rollback after Contract
  is restore-from-backup, not a flag flip.
- Stop and escalate if retention, PII, compliance, or audit needs
  make the drop lossy, or if any consumer of the table is unknown.

### Backfill rules (Migrate, or a separate Backfill phase)

- Atomic conditional update — do not read-then-write from a
  snapshot. Use a single statement (EF Core `ExecuteUpdate` /
  provider-supported SQL in the Liquibase changeset) that reads the
  old value under the row lock and writes only where the new value
  is `NULL`:

  ```sql
  UPDATE users
  SET email_address = email
  WHERE id = ? AND email_address IS NULL;
  ```

  Whichever commits first wins: if a dual-write lands first, the
  new value is no longer `NULL` and the backfill skips; if the
  backfill lands first, the dual-write rewrites both columns from
  the current old value in the same transaction. No version or
  timestamp guard column is needed for this form.
- If read and write must be separate (e.g. conversion in code),
  capture the `old_col` value and a monotonic `version` / `updated_at`
  at read time and write conditionally on equality of both, plus
  `new_col IS NULL`:

  ```sql
  UPDATE users
  SET new_col = convert(old_value)
  WHERE id = ? AND new_col IS NULL
    AND old_col = ? AND version = ?;
  ```

  Every dual-write must bump `version` / `updated_at` atomically
  with the old+new write. If affected rows = 0, the row changed —
  leave it for a fresh re-read; never overwrite a newer value.
- Drain, do not do one pass: loop passes, checkpointed by last
  `id` (keyset pagination: `WHERE id > last_seen AND new_col IS NULL
  ORDER BY id LIMIT n`), until zero `NULL`s. A single pass is
  insufficient while `N-1` pods still write old-only.
- Batch size is not a fixed 500–1000. Size it to keep lock
  duration and index maintenance short for that table — small
  batches and, where the provider supports it, skip-locked row
  locking on hot tables, short transaction per batch, no `OFFSET`, no
  long transactions, use provider-supported online / non-blocking
  index creation, rate-limit if hot.
  Re-running must be idempotent (conditional update, not blind
  insert).
- Verify before switching reads: row counts match, sample-check
  conversions, and check for `NULL`s if Contract will enforce
  `NOT NULL`.
- Make the backfill pausable via a flag. Record progress so it can be
  resumed, not restarted from scratch.

### Contract gate

Human-verified, manually — no automation, and the agent does not
collect evidence or verify. Zero old-shape writes is manual
verification by a human, not inferred from Phase 2 deployment or
the migration history table. Do not drop until a human has
manually confirmed all are true:

- All `N-1` pods are gone (not just "PR merged").
- Zero old-shape writes observed over a soak window.
- Backfill verified: no `NULL`s / no remaining old-only data.
- Backup taken and restore plan documented.
- PII/retention checked: dropping a column may be a compliance issue.
- FK integrity verified: if a table is renamed, all referencing FKs
  point at the new table and no orphans exist in the old table.
- Zero old-table reads verified: for a dropped table, zero reads
  *and* writes over a soak window, and dependent FKs/views/procs
  removed — not just zero writes.

If any gate fails, stop and report — do not merge Contract.

## Test tailoring

Find affected tests by *more than* stem matching:

- Changed test files in the diff are always affected.
- Stem match: `UserService.cs` → `UserServiceTests.cs` /
  `UserServiceTest.cs` in the test project (`*Tests.cs`,
  `*Test.cs`), plus matching `.cs` test files in the same project.
- Grep imports/usages of changed modules to find indirect tests,
  shared fixtures, contract/integration/E2E tests, and snapshot/golden
  files. A test that only uses a shared fixture may still break.

Tailor each affected test independently for each phase:

- **Expand:** tests must pass with old **and** new shapes. Keep
  assertions that read/write the old shape; add/keep dual-write
  assertions. Gate (do not delete) tests that assert the legacy shape
  is gone. Add a dual-schema test: run the suite against the old schema
  and the new schema.
- **Migrate:** switch assertions to the new shape behind the flag,
  verify backfill and dual-write. Gate old-shape-only assertions that
  must survive until Contract.
- **Contract:** the legacy shape is gone. The agent ungates and
  updates tests gated in Expand/Migrate in this same PR — update
  tests that assert the old shape to the new one, delete obsolete
  old-shape tests, assert removal / `NOT NULL` enforcement. A human
  reviews the ungating and verifies CI, but the agent does the edit.

Rules:

- Prefer gating/skipping old-shape assertions in Expand/Migrate with a
  **shape-aware** mechanism (env/flag check, not unconditional
  skip) so the test reactivates in Contract;
  the agent ungates it in the Contract PR, and a human reviews the
  ungating and verifies CI.
- Never invent fixtures, credentials, or test infrastructure the file
  does not already use.
- If unsure whether a test needs changing, record a verification note
  and escalate — do not silently leave a broken test to block CI.
  A wrong test edit can break CI; a missing one is caught by review.

## Execution (only after confirmation)

Use `gh stack` for the stacked PR chain — it creates, pushes, and
rebases the stack, handling base-branch moves and the rebase needed
when the first PR is merged. Do not hand-manage the base branches
or rebase individual branches out of order. Feature branches only
— never force-push to a protected branch. If `gh stack` is not
available, stop and escalate — do not fall back to hand-managed
stacked branches.

Branch names (slug: lowercase, hyphenated, derived from the change;
sanitize non-alphanumerics):

- `feat/<slug>-1-expand` → based on base
- `feat/<slug>-2-migrate` → based on `-1-expand`
- `feat/<slug>-3-contract` → based on `-2-migrate`

This is one chain in the single repo — one PR per phase, spanning
all affected files. Do not create one chain per package or repo.

(Add `-backfill` between Expand and Migrate only if you chose a fourth
phase.) Phase by behavior, not by file: a shared file appears in
Expand, Migrate, and Contract with phase-specific hunks — additive
only in Expand (dual-write the new shape, keep the old path intact),
flag switch in Migrate (switch reads behind the flag, keep
dual-writes), removal in Contract (remove the old write path / drop
the column). Never include Contract changes (drops, deletions) in
Expand, and never include Migrate changes (read switches) in Expand.
If a hunk is truly inseparable (one change both adds the dual-write
and removes the old write), do not bundle it into Expand — extract a
helper so the additive part and the removal are separate hunks, or
escalate if it cannot be split without breaking an intermediate
phase. Each stacked PR must pass its own CI; do not merge the next
phase until a human manually verifies the previous one is deployed
and all pods are updated.

### PR titles and descriptions

Append the sequence number and phase sign to every PR title and
start the description with the same marker, so the stack is readable
from the PR list alone. Use the total phase count for the stack
(not always 3):

- Title: `[<n>/<total>] [<Phase>] <slug>: <summary>`
  - `[1/3] [Expand] users-email-rename: add email_address`
  - `[2/3] [Migrate] users-email-rename: backfill and switch reads`
  - `[3/3] [Contract] users-email-rename: drop email`
  - Four phases: `[1/4] [Expand] …`, `[2/4] [Backfill] …`,
    `[3/4] [Migrate] …`, `[4/4] [Contract] …`
- Description header:

  ```markdown
  > Phase <n>/<total> — [<Phase>] `feat/<slug>-<n>-<phase>`
  > Stack: 1 → 2 → 3 — depends on: <previous PR link or `base`>
  > Deploy order: <migration before code, code before drop>
  > Gate: do not merge until <previous phase deployed and verified>
  ```

  Then the phase summary, checklist, test tailoring, and rollback
  notes from the plan. Link the previous and next PRs in the stack.

## Output format

Present the plan as markdown:

```markdown
## Plan `<slug>` (base: `main`)

### Breaking findings
- `<file>:<line>` — <signal> — why N-1 breaks — confidence: <high|low>

### Phase 1 — Expand: <title>
<summary>

Files: `<path>`, `<path>`

Checklist:
- [ ] ...

Test tailoring:
- `<path>`: gate — <reason>
- Verify: <verification>

Rollback: <rollback notes>

### Phase 2 — Migrate & Switch: <title>
...

### Phase 3 — Contract: <title>
...
```

Each phase must have a title, summary, files, checklist, test tailoring,
verification, and rollback notes. State the deploy order within the
phase (migration before code, code before drop), the feature flag and
its default, its Helm chart and values key (if an env-var flag), the
per-environment flip (values override / `helm upgrade --set`), and
the gate for the next phase. If a phase needs no file
changes, say so explicitly rather than inventing one. Include open
questions, unknowns (external consumers, data mappings), and risks.

## Examples

### Rename `users.email` → `users.email_address` (column)

- **Expand:** add nullable `email_address`, dual-write both columns,
  dual-read with fallback to `email`, regenerate clients, tests pass
  against old and new schema.
- **Migrate:** backfill `email_address` in batches (idempotent, only
  where missing), switch reads behind a flag, keep dual-writes.
- **Contract:** verify zero writes to `email` and no `NULL`s in
  `email_address`, backup, then drop `email` and enforce `NOT NULL`.

### Rename `users` → `user_accounts` (table, FK parent)

- **Expand:** create shadow `user_accounts` (same PK, unique indexes,
  outgoing FKs), dual-write both tables with the same explicit id,
  read-only view for read-only consumers.
- **Migrate:** backfill by PK, then add a second FK on
  `orders.user_id → user_accounts(id)` using a provider-supported
  non-enforcing / deferred FK where available (gate referencing
  inserts until backfill is complete if the provider enforces FKs
  immediately; parent service rolls out first). Keep `RESTRICT` on
  both FKs.
- **Contract:** drop old FKs, drop `users`, verify no orphans.
  Restore final `ON DELETE CASCADE` only here.

### Rename a DTO field: `User.email` → `User.emailAddress` (API)

- **Expand:** serialize both `email` and `emailAddress`, accept both
  on input; generated clients tolerate the extra field.
- **Migrate:** switch writers to `emailAddress` behind a flag,
  keep reading both; old clients still parse `email`.
- **Contract:** stop writing `email`, then drop it from the DTO and
  regenerate clients. Verify zero old-shape writes over a soak.

### Add `NOT NULL` column with no default (e.g. `tenant_id`)

- **Expand:** add nullable `tenant_id`, dual-write with a default
  tenant for new rows only where safe; old `INSERT`s without it
  still work.
- **Migrate:** backfill `tenant_id` for existing rows (batch,
  resumable), then enforce the default/derived value behind a flag.
- **Contract:** verify no `NULL`s, then `SET NOT NULL` + default.
  If the mapping is lossy (unknown tenant), escalate — don't guess.

### Change a field type: `order.amount` `INT` → `DECIMAL(10,2)`

- **Expand:** add `amount_cents`/`amount_decimal` alongside `amount`,
  dual-write both, dual-read with conversion; old readers ignore
  the new column.
- **Migrate:** backfill with a lossless conversion only; switch
  reads behind a flag.
- **Contract:** drop `amount` after zero old writes. If conversion
  is lossy (e.g. `float → int`), stop and escalate.

### Tighten a constraint: add unique index on `users.email`

- **Expand:** deduplicate in batches first, then create the unique
  index in a provider-supported non-enforcing / filtered form where
  available (or a partial index); old writes still succeed if the
  index is not enforced. If the provider cannot defer enforcement,
  deduplicate fully before creating the index.
- **Migrate:** dedupe and backfill, then enable enforcement behind
  a flag, watch for violations.
- **Contract:** make the unique constraint permanent, verify no
  duplicates. Never enforce on dirty data.

### Change a queue / messaging payload (C#) (add then remove a field)

- **Expand:** add the new field, keep the old one, bump the schema
  version; consumers ignore unknown fields.
- **Migrate:** switch producers to the new field behind a flag,
  keep old field for `N-1` consumers; version cache/queue keys.
- **Contract:** remove the old field only after all `N-1`
  consumers are gone and no old-version messages remain.

### Remove a config/env var (`LEGACY_FLAG` → `FEATURE_X`)

- **Expand:** add `FEATURE_X: "false"` to the Helm chart's default
  values and render it as a container env var; read both vars with a
  fallback, deprecate the old one. Do not bake the flag into the image.
- **Migrate:** flip `FEATURE_X` per environment via
  `values-<env>.yaml` or `helm upgrade --set env.FEATURE_X="true"`
  (rolling restart), and alert on old-var usage.
- **Contract:** remove the old var and its fallback after zero
  usage is observed, and remove `FEATURE_X` from the chart if it no
  longer gates anything.

### Drop a table with no replacement (`sessions`)

- **Expand:** archive `sessions` to a cold store in batches with
  count verification; stop new writes behind a flag.
- **Migrate:** switch reads to the archive, verify zero reads and
  writes over a soak, drop dependent FKs/views.
- **Contract:** backup, verify dependents removed, drop the table.
  Rollback is restore-from-backup.

### Two phases only: internal-only, no external contract

- **Expand:** add the new field, keep the old one (e.g. API field
  rename with no stored data, all consumers in the same repo/stack).
- **Contract:** drop the old field after all consumers switch.
  Two phases is safe only when old field removal is internal-only
  and there is no external contract — no external/third-party
  clients and no persisted payloads carrying the old shape. If any
  external consumer exists, use three phases: Migrate switches
  writers behind a flag, keeps reading both, and verifies zero
  old-shape reads/writes externally before Contract drops the old
  field. "No backfill" does not imply "no migration needed."

## Safety rules

- Never merge Migrate before a human manually verifies Expand is
  deployed, all pods are updated, and the Expand migration is
  present in the history table (`DATABASECHANGELOG` for Liquibase,
  `__EFCoreHistory` for EF Core); never merge Contract before a
  human manually verifies all `N-1` pods are gone and zero old-shape
  writes are observed. Verification is human and manual — the agent
  does not collect evidence or verify.
- Never bake a feature flag into a `Dockerfile` `ENV` or image tag,
  and never remove a Helm env entry or legacy fallback before all
  `N-1` pods are gone.
- Never assert a legacy shape is gone in Expand.
- Never delete tests in Expand/Migrate — gate them instead.
- Dry-run first. Present the plan and get confirmation before any git
  or GitHub writes.
- Stop and escalate when: the diff is empty or has no breaking
  changes, a data mapping is lossy or ambiguous, an external consumer
  cannot be identified, no feature flag is possible, or a backfill
  cannot be verified. Do not invent phases, mappings, or consumers.

## Skill evals (regression tests for this skill)

Prove the skill works with a small golden-fixture eval harness —
meta-level validation of the skill, distinct from the human-manual
verification of a real deployment.

- **Fixtures:** small synthetic .NET (C#) repos (EF Core + Liquibase,
  single repo, Helm only), covering at least two EF-supported
  relational backends (e.g. PostgreSQL and SQL Server) with the same
  plan shape, each on a branch with one breaking
  change: column rename, `NOT NULL` with no default, DTO rename
  with external consumers, DTO rename internal-only, type change,
  tightened unique constraint, additive-only (negative — no
  decomposition), and entity/Liquibase drift (escalate, do not
  decompose).
- **Golden expected plans:** for each fixture, a checked-in
  expected plan — phase count, order, dual-write/dual-read,
  backfill strategy, flag name and Helm shape, gates, and test
  tailoring.
- **Run:** dry-run only — no branches, PRs, or merges. Diff the
  generated plan against the golden plan.
- **Bad-plan checks:** machine-checkable failures, plus human
  review — Contract changes in Expand; drop before backfill;
  old-only or new-only writer; backfill overwriting a newer
  dual-write (no atomic conditional update); two-phase DTO with
  external consumers; flag baked into the image, non-Helm
  mechanism, or JS `=== "true"` parsing; backend-specific syntax
  (e.g. PostgreSQL-only constructs) used without provider support;
  fixed 500–1000 batch,
  `OFFSET`, or long transactions; missing gates before
  Migrate/Contract.
- **Regression gate:** run the harness on every `SKILL.md` change;
  a plan regression blocks the edit.
