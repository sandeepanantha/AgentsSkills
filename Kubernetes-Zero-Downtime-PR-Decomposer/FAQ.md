# Frequently Asked Questions

Answers for the [Kubernetes Zero-Downtime PR Decomposer](SKILL.md)
skill. The skill itself is a single [`SKILL.md`](SKILL.md) file;
see the [README](README.md) for installation and usage.

## What problem does this skill solve for my app?

It helps you update your app's database or internal connections
without crashing the system for active users. It takes a single big,
breaking change and breaks it into small, safe steps — **Expand**,
**Migrate**, and **Contract** — so old and new versions of your code
can work together during a Kubernetes rolling deployment, until
every `N-1` (old) pod is gone.

## What kind of project do I need to have to use this?

A single code repository for a .NET project written in C#, using:

- **Entity Framework Core** for data management
- **Liquibase** for database changes
- **Helm** for Kubernetes deployments

Any relational database is in scope so long as both the EF Core
provider and Liquibase support it — the skill identifies the
provider from the repo and does not assume a specific database
(e.g. PostgreSQL, SQL Server, MySQL, or SQLite).

## What kinds of changes should I use it for?

Use it when a change would break `N-1` pods during a rolling
upgrade, for example:

- Dropped or renamed columns or tables
- A `NOT NULL` column with no default
- Removed or renamed DTO fields or API endpoints
- A changed field type, or an added required request field
- Tightened FK, unique, or check constraints
- Changed queue / messaging payload or cache shapes
- Removed or changed config / environment variables

The skill detects breaking changes from entity definitions first
(EF Core entities and their Liquibase changesets), then verifies
against the diff and consumers — not from a diff alone.

## What exactly will I receive after the skill runs?

First, a **dry-run plan** describing how to expand the schema,
migrate the data, and then safely remove the old parts. The skill
does not create branches, push, or open PRs without your explicit
confirmation.

Once you approve the plan, the skill creates a series of linked
**stacked PRs** in your repository — one per phase — for you to
review and merge one by one, in order.

## What are Expand, Migrate, and Contract?

1. **Expand** — additive only: new nullable columns/fields,
   dual-writes, dual-reads with fallback to the old shape. Old
   code keeps working against the new schema. Deploy the
   migration first, then the code.
2. **Migrate & Switch** — backfill existing data, switch reads
   behind a feature flag (an env var set via the Helm chart),
   and keep dual-writes until all `N-1` pods are gone.
3. **Contract** — remove dual-writes, drop legacy
   columns/fields, and enforce `NOT NULL`. Irreversible — only
   after a backup and verified zero old-shape writes.

The feature flag is the switch, not the merge: Migrate must be
reversible by flipping the flag, not only by redeploying old code.

## How many phases will my change be split into?

The default is three phases. Not every change needs three:

- **Two phases** — when old-field removal is internal-only and
  there is no external contract (e.g. a DTO field removal with
  no stored data, all consumers in the same repo/stack, and no
  external or persisted payloads carrying the old shape).
- **Four phases** — when backfill is large or risky enough to be
  its own phase (a `Backfill` phase between Expand and Migrate),
  or when a rename plus type change need separate dual-write
  windows.
- **No decomposition** — when the change is purely additive, or
  when no backwards-compatible path exists (lossy conversion,
  key rotation, incompatible serialization). The skill stops and
  escalates instead of inventing phases.

## Are there any setups this skill cannot handle?

Yes. In particular, it does not work for:

- Projects written in languages other than .NET / C# (e.g. Java
  or Python)
- Monorepos, multi-repository, or cross-repo setups
- Deployment tools other than Helm, such as Terraform,
  Kustomize, or plain Kubernetes manifests
- Other ORMs or database migration frameworks
- Single-instance deployments (the problem is `N-1` pods in a
  rolling deployment)
- Changes that cannot be made backwards-compatible (e.g. lossy
  conversions)

If the change spans multiple repos, or an entity definition and
its Liquibase changeset disagree, the skill escalates rather
than decomposing from one source alone.

## How do I tell my agent to start using this skill?

Point your agent to a branch in your repository that contains a
breaking change — for example, a renamed database column or a
modified API field — and ask it to decompose that change into a
safe rollout plan using this skill. For example:

```text
Use the kubernetes-zero-downtime-pr-decomposer skill on branch
<your-branch>. It contains a breaking change (e.g. a renamed
database column). Present a dry-run Expand → Migrate → Contract
plan first; do not create branches or PRs until I approve it.
```

## Does the skill automatically merge and deploy the changes for me?

No. The skill creates the plan and the code changes, but a human
must manually verify each step. You must confirm that each phase
is fully deployed — merged is not enough; the migration must be
present in the history table (`DATABASECHANGELOG` for Liquibase,
`__EFCoreHistory` for EF Core) and all pods updated — before
merging the next PR. The agent does not verify rollout status or
collect evidence itself.

In particular, Contract is only merged after a human has
manually confirmed all `N-1` pods are gone, zero old-shape
writes were observed over a soak window, the backfill is
complete, and a backup with a restore plan has been taken.

## Does it need a feature flag, and where does it live?

Yes, Migrate switches reads behind a feature flag. The flag is
a plain env var rendered from the Helm chart (e.g.
`env: FEATURE_X: "false"`, flipped with
`helm upgrade --set env.FEATURE_X="true"`), not baked into a
`Dockerfile` `ENV` or image tag. It is runtime config, so
flipping it requires a rollout, not a live change to a running
pod.

## How do I install the skill?

See the [README](README.md#installation): with `npx` (the
package is not yet published to npm, so from a local clone use
`npx --package=./ kubernetes-zero-downtime-pr-decomposer`), by
copying `SKILL.md` into your harness's skills directory, or via
the `skills` CLI (`npx skills add sandeepanantha/AgentsSkills`).
