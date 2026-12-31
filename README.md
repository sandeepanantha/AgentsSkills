# AgentsSkills

A collection of **reusable agent skills** — self-contained, portable
instructions that coding agents (Claude Code, Codex, and other
Agent-Skills-compatible harnesses) can load and apply to any project.

Each skill lives in its own directory in this repository, with a single
`SKILL.md` as the core definition. Skills are designed to be copied or
installed into a project's (or global) skills directory, so the same
skill can be reused across repos and teams without duplicating the
instructions.

## Skills

| Skill | Description |
|---|---|
| [`Kubernetes-Zero-Downtime-PR-Decomposer`](Kubernetes-Zero-Downtime-PR-Decomposer/) | Decomposes breaking changes in .NET (C#) projects using EF Core and Liquibase into zero-downtime stacked PRs (Expand → Migrate → Contract) for Kubernetes rolling deployments. |
| [`DataIsolation-MultiTenant-SAS-MSSQLServer`](DataIsolation-MultiTenant-SAS-MSSQLServer/) | **data-isolation-multitenant-sas-mssql-server** — fail-closed, database-level multi-tenant data isolation in shared-schema Microsoft SQL Server with .NET, EF Core, and Okta/Auth0 (sealed tenant envelope, closed DAL, `DbConnectionInterceptor` `SESSION_CONTEXT`, RLS `FILTER` + `BLOCK`). |
| [`Dotnet-MultiTenant-Strategy-Factory`](Dotnet-MultiTenant-Strategy-Factory/) | **dotnet-multitenant-strategy-factory** — clean multi-tenant business rules in shared-microservice, shared-database .NET 8+ applications using Strategy + Factory via Keyed Dependency Injection, composable pipelines, and NetArchTest guardrails. |

## What is a skill?

A skill is a set of reusable instructions, conventions, and workflows
that an agent follows when a task matches its scope — e.g. how to
decompose a breaking change safely, what to check first, and what to
avoid. The skill itself is a single `SKILL.md` file; supporting files
(`README.md`, installer, `package.json`) document and distribute it.

Skills are harness-agnostic: install `SKILL.md` into the skills
directory your harness reads, and invoke the skill by name.

## Installation

### Manual install (recommended)

Clone this repository, then copy the skill's `SKILL.md` into the
skills directory for your harness:

```bash
git clone https://github.com/sandeepanantha/AgentsSkills.git
```

- **Claude Code:** `.claude/skills/<skill-name>/SKILL.md`
- **Codex / generic Agent Skills:** `.agents/skills/<skill-name>/SKILL.md`
  or `.codex/skills/<skill-name>/SKILL.md`
- **Global (all projects):** `~/.claude/skills/<skill-name>/SKILL.md`

Example:

```bash
mkdir -p .claude/skills/kubernetes-zero-downtime-pr-decomposer
cp Kubernetes-Zero-Downtime-PR-Decomposer/SKILL.md \
  .claude/skills/kubernetes-zero-downtime-pr-decomposer/SKILL.md
```

The `DataIsolation-MultiTenant-SAS-MSSQLServer` skill ships an `npx`
installer (`bin/install.js`):

```bash
npx data-isolation-multitenant-sas-mssql-server
```

Or install it manually the same way:

```bash
mkdir -p .claude/skills/data-isolation-multitenant-sas-mssql-server
cp DataIsolation-MultiTenant-SAS-MSSQLServer/SKILL.md \
  .claude/skills/data-isolation-multitenant-sas-mssql-server/SKILL.md
```

The `Dotnet-MultiTenant-Strategy-Factory` skill ships an `npx`
installer (`bin/install.js`):

```bash
npx dotnet-multitenant-strategy-factory
```

> **Not yet published to npm.** From a local clone, use
> `npx --package=./Dotnet-MultiTenant-Strategy-Factory dotnet-multitenant-strategy-factory`,
> or install it manually the same way as above:
>
> ```bash
> mkdir -p .claude/skills/dotnet-multitenant-strategy-factory
> cp Dotnet-MultiTenant-Strategy-Factory/SKILL.md \
>   .claude/skills/dotnet-multitenant-strategy-factory/SKILL.md
> ```

See each skill's own `README.md` for skill-specific installation
options (e.g. `npx` installer or the Skills CLI).

## Adding a skill

1. Create a directory named after the skill, e.g. `My-Skill/`.
2. Add a `SKILL.md` with frontmatter (`name`, `description`) and the
   skill's instructions.
3. Add a `README.md` describing installation and usage.
4. Add a row to the **Skills** table above.

There is no build step — skills are plain Markdown, versioned with Git.

## Repository layout

```
<Skill-Name>/
  SKILL.md        # the skill (single file)
  README.md       # installation and usage for this skill
  grill.md        # grill questions and decisions (where applicable)
  templates/      # ready-to-adapt code (where applicable)
  package.json    # npm metadata + installer entry (where applicable)
  bin/install.js  # zero-dependency installer (where applicable)
```

For example, `DataIsolation-MultiTenant-SAS-MSSQLServer/` has a
`SKILL.md`, `README.md`, `grill.md` (the 30 grill questions behind
the decisions), `templates/` (sealed envelope, DAL,
`DbConnectionInterceptor`, RLS SQL, middleware, tests, and brownfield
migration), `package.json`, and `bin/install.js` — so it can be
installed with `npx data-isolation-multitenant-sas-mssql-server`.
