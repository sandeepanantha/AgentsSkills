# Kubernetes Zero-Downtime PR Decomposer

An agent skill for .NET (C#) projects using EF Core and Liquibase
that decomposes breaking changes into stacked PRs
(Expand → Migrate → Contract) so old and new shapes coexist during a
Kubernetes rolling deployment, until every `N-1` pod is gone. Any
relational database is in scope so long as the EF Core provider and
Liquibase support it — no assumption about a specific database.

The skill itself is a single [`SKILL.md`](SKILL.md) file.

## Demo

▶ **60-second demo** — [`video/demo.mp4`](video/demo.mp4), showing a
breaking `user_email` column rename decomposed into stacked
Expand → Migrate → Contract PRs. (GitHub renders README as static
Markdown, so the MP4 is linked rather than played inline — open it
in any media player, or upload it to YouTube for an embeddable
player.)

The interactive version lives at [`video/index.html`](video/index.html)
(open it in a browser, or with `?autoplay=1`). Re-generate the MP4
from the DOM animation with [`video/record.py`](video/record.py):

```bash
python -m pip install playwright && python -m playwright install chromium
python video/record.py   # writes video/demo.mp4 (1920×1080, 30 fps)
```

## Frequently asked questions

See the expanded [FAQ.md](FAQ.md) for more questions, including
phase counts, feature flags, and unsupported setups.

### What problem does this skill solve for my app?

It helps you update your app's database or internal connections without
crashing the system for active users. It takes a single big, breaking
change and breaks it into small, safe steps — **Expand**, **Migrate**,
and **Contract** — so old and new versions of your code can work
together during a Kubernetes rolling deployment, until every `N-1`
(old) pod is gone.

### What kind of project do I need to have to use this?

A single code repository for a .NET project written in C#, using:

- **Entity Framework Core** for data management
- **Liquibase** for database changes
- **Helm** for Kubernetes deployments

Any relational database is in scope so long as both the EF Core provider
and Liquibase support it — the skill identifies the provider from the
repo and does not assume a specific database.

### What exactly will I receive after the skill runs?

First, a **dry-run plan** describing how to expand your database, migrate
the data, and then safely remove the old parts. The skill does not
create branches, push, or open PRs without your explicit confirmation.

Once you approve the plan, the skill creates a series of linked
**stacked PRs** in your repository — one per phase — for you to review
and merge one by one, in order.

### Are there any setups this skill cannot handle?

Yes. In particular, it does not work for:

- Projects written in languages other than .NET / C# (e.g. Java or Python)
- Monorepos, multi-repository, or cross-repo setups
- Deployment tools other than Helm, such as Terraform or Kustomize
- Other ORMs or database migration frameworks

### How do I tell my agent to start using this skill?

Point your agent to a branch in your repository that contains a breaking
change — for example, a renamed database column or a modified API field —
and ask it to decompose that change into a safe rollout plan using this
skill. For example:

```text
Use the kubernetes-zero-downtime-pr-decomposer skill on branch
<your-branch>. It contains a breaking change (e.g. a renamed database
column). Present a dry-run Expand → Migrate → Contract plan first;
do not create branches or PRs until I approve it.
```

### Does the skill automatically merge and deploy the changes for me?

No. The skill creates the plan and the code changes, but a human must
manually verify each step. You must confirm that each phase is fully
deployed and the database is updated before merging the next PR —
the agent does not verify rollout status or collect evidence itself.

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
FAQ.md          # frequently asked questions
package.json    # npm package metadata + bin entry
bin/install.js  # zero-dependency npx installer
```

## Development

Edit `SKILL.md`, then commit and push. There is no build step.

To publish the `npx` package: `npm login` then `npm publish`.
Until then, `npx --package=./ kubernetes-zero-downtime-pr-decomposer` works
from a local clone only.
