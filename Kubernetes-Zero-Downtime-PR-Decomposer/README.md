# Kubernetes Zero-Downtime PR Decomposer

An agent skill for .NET (C#) projects using EF Core and Liquibase
that decomposes breaking changes into stacked PRs
(Expand → Migrate → Contract) so old and new shapes coexist during a
Kubernetes rolling deployment, until every `N-1` pod is gone. Any
relational database is in scope so long as the EF Core provider and
Liquibase support it — no assumption about a specific database.

The skill itself is a single [`SKILL.md`](SKILL.md) file.

## Installation

### Install with `npx`

The package ships a zero-dependency installer (`bin/install.js`):

```bash
npx kubernetes-zero-downtime-pr-decomposer
```

This installs `SKILL.md` to
`./.claude/skills/kubernetes-zero-downtime-pr-decomposer/SKILL.md`.

Options:

```bash
npx kubernetes-zero-downtime-pr-decomposer --global            # ~/.claude/skills/…
npx kubernetes-zero-downtime-pr-decomposer --target .agents/skills   # custom skills dir
```

If an existing `SKILL.md` differs from the packaged one, the
installer shows the diff and refuses to overwrite without `--force`;
identical installs are a no-op.

> **Not yet published to npm.** Until `npm publish` is run, the bare
> `npx kubernetes-zero-downtime-pr-decomposer` form will fail. From a local
> clone, use:
>
> ```bash
> npx --package=./ kubernetes-zero-downtime-pr-decomposer
> ```
>
> Publishing requires an npm login (`npm adduser`); once published,
> `npx kubernetes-zero-downtime-pr-decomposer` works from anywhere.

### Manual install (recommended)

```bash
git clone https://github.com/sandeepanantha/AgentsSkills.git
```

Then navigate into the skill directory:

```bash
cd Kubernetes-Zero-Downtime-PR-Decomposer
```

Then copy the skill into the skills directory for your harness:

- **Claude Code:** `.claude/skills/kubernetes-zero-downtime-pr-decomposer/SKILL.md`
- **Codex / generic Agent Skills:** `.agents/skills/kubernetes-zero-downtime-pr-decomposer/SKILL.md`
  or `.codex/skills/kubernetes-zero-downtime-pr-decomposer/SKILL.md`
- **Global (all projects):** `~/.claude/skills/kubernetes-zero-downtime-pr-decomposer/SKILL.md`

Example:

```bash
mkdir -p .claude/skills/kubernetes-zero-downtime-pr-decomposer
cp SKILL.md .claude/skills/kubernetes-zero-downtime-pr-decomposer/SKILL.md
```

### Via the Skills CLI (if available)

If your harness provides the `skills` CLI, it can fetch the skill
directly from this repository:

```bash
npx skills add sandeepanantha/AgentsSkills
```

If `npx skills` is not available in your environment, use the manual
install above.

## Usage

Invoke the skill by name when a change would break `N-1` pods during
a rolling upgrade — e.g. dropped/renamed columns or tables, `NOT NULL`
without a default, removed/renamed API or DTO fields, tightened
FK/unique constraints, or changed queue/cache shapes.

The skill always presents a **dry-run plan first** and does not create
branches, push, or open PRs without explicit confirmation.

## Examples

See [SKILL.md](SKILL.md) for worked examples, including:

- Column rename: `users.email` → `users.email_address`
- Table rename with FKs: `users` → `user_accounts` (shadow table,
  provider-supported non-enforcing / deferred second FK)
- DTO field rename, `NOT NULL` without a default, field type change,
  unique constraint tightening
- Queue / messaging payload, cache versioning, config removal
- Dropping a table with no replacement (archive first)
- Single-repo producer + consumer in one stacked PR
- Two-phase changes with no data migration

## Phases

1. **Expand** — additive only: new nullable columns/fields,
   dual-writes, dual-reads. Old code keeps working.
2. **Migrate & Switch** — backfill data, switch reads behind a
   feature flag, keep dual-writes until all `N-1` pods are gone.
3. **Contract** — drop legacy shapes, enforce `NOT NULL`. Irreversible,
   only after verified zero old-shape writes.

Not every change needs three phases: two phases when there is no data
migration, four when backfill needs its own phase, and no decomposition
for purely additive or irrecoverably lossy changes.

## Repository

```
SKILL.md        # the skill (single file)
README.md       # this file
package.json    # npm package metadata + bin entry
bin/install.js  # zero-dependency npx installer
```

## Development

Edit `SKILL.md`, then commit and push. There is no build step.

To publish the `npx` package: `npm login` then `npm publish`.
Until then, `npx --package=./ kubernetes-zero-downtime-pr-decomposer` works
from a local clone only.
