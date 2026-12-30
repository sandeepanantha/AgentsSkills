# dotnet-multitenant-strategy-factory

An AI agent skill bundle for implementing clean, maintainable tenant-specific business rules in shared-microservice, shared-database **.NET 8+** applications using the **Strategy + Factory patterns** powered by **.NET Keyed Dependency Injection**.

## What's Included

- `SKILL.md` — Core architectural invariants, Tier 1–3 selection matrix, step-by-step workflow, and anti-patterns.
- `package.json` — Ready-to-publish npm package metadata for skill registries.
- `templates/StrategyContract.cs.template` — Capability-named `I*Strategy` contract and concrete policy implementations.
- `templates/StrategyFactory.cs.template` — Keyed DI `I*StrategyFactory` resolver supporting both default fallback and fail-closed modes.
- `templates/RulePipeline.cs.template` — Composable `IRuleStep<TContext>` pipeline runner for ordered multi-step tenant rules.
- `templates/ServiceCollectionExtensions.cs.template` — Clean `AddTenantBusinessRules()` DI registration helper.
- `tests/StrategyRegistrationTests.cs.template` — Reflection-based unit tests verifying every strategy implementation is keyed in DI.
- `tests/TenantArchitectureTests.cs.template` — `NetArchTest` guardrails preventing `TenantId` leaks into services and tenant-named strategy classes.

## Quick Start

1. Extract this archive into your skills directory (e.g., `.github/skills/dotnet-multitenant-strategy-factory` or `~/.claude/skills/dotnet-multitenant-strategy-factory`).
2. Or publish directly to npm:
   ```bash
   cd dotnet-multitenant-strategy-factory
   npm publish --access public
   ```
