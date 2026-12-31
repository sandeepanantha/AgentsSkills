# dotnet-multitenant-strategy-factory

An AI agent skill bundle for implementing clean, maintainable tenant-specific business rules in shared-microservice, shared-database **.NET 8+** applications using the **Strategy + Factory patterns** powered by **.NET Keyed Dependency Injection**.

## What's Included

- `SKILL.md` — Core architectural invariants, Tier 1–3 selection matrix, step-by-step workflow, and anti-patterns.
- `DOCS.md` — File-by-file guide to every file in the bundle.
- `examples/InvoiceProcessing/` — Complete, self-contained .NET 8+ Strategy + Factory example.
- `bin/install.js` — Zero-dependency installer (`npx dotnet-multitenant-strategy-factory`).
- `package.json` — Ready-to-publish npm package metadata for skill registries.
- `templates/StrategyContract.cs.template` — Capability-named `I*Strategy` contract and concrete policy implementations.
- `templates/StrategyFactory.cs.template` — Keyed DI `I*StrategyFactory` resolver supporting both default fallback and fail-closed modes.
- `templates/RulePipeline.cs.template` — Composable `IRuleStep<TContext>` pipeline runner for ordered multi-step tenant rules.
- `templates/ServiceCollectionExtensions.cs.template` — Clean `AddTenantBusinessRules()` DI registration helper.
- `tests/StrategyRegistrationTests.cs.template` — Reflection-based unit tests verifying every strategy implementation is keyed in DI.
- `tests/TenantArchitectureTests.cs.template` — `NetArchTest` guardrails preventing `TenantId` leaks into services and tenant-named strategy classes.

## Installation

### Install with `npx`

The package ships a zero-dependency installer (`bin/install.js`):

```bash
npx dotnet-multitenant-strategy-factory
```

This installs `SKILL.md` to
`./.claude/skills/dotnet-multitenant-strategy-factory/SKILL.md`.

Options:

```bash
npx dotnet-multitenant-strategy-factory --global            # ~/.claude/skills/…
npx dotnet-multitenant-strategy-factory --target .agents/skills   # custom skills dir
```

If an existing `SKILL.md` differs from the packaged one, the
installer shows the diff and refuses to overwrite without `--force`;
identical installs are a no-op.

> **Not yet published to npm.** Until `npm publish` is run, the bare
> `npx dotnet-multitenant-strategy-factory` form will fail. From a local
> clone, use:
>
> ```bash
> npx --package=./Dotnet-MultiTenant-Strategy-Factory dotnet-multitenant-strategy-factory
> ```
>
> Publishing requires an npm login (`npm login`); once published,
> `npx dotnet-multitenant-strategy-factory` works from anywhere.

### Manual install

```bash
mkdir -p .claude/skills/dotnet-multitenant-strategy-factory
cp Dotnet-MultiTenant-Strategy-Factory/SKILL.md \
  .claude/skills/dotnet-multitenant-strategy-factory/SKILL.md
```
