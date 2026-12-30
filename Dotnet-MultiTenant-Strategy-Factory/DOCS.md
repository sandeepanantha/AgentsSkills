# dotnet-multitenant-strategy-factory — File-by-File Guide

This document explains every file included in the **`dotnet-multitenant-strategy-factory`** AI agent skill bundle and how they fit together at runtime.

---

## 1. Root Package & Agent Instructions

* **`SKILL.md`:** The core instruction manual read by AI coding agents (Claude Code, GitHub Copilot, Pi, etc.). It defines the five architectural invariants, the Tier 1–3 decision matrix, step-by-step refactoring instructions, and anti-patterns to reject.
* **`README.md`:** Human-facing documentation explaining the repository layout, what every file does, and how to install or publish the skill.
* **`package.json`:** The npm package manifest allowing the skill to be published to npm and installed via CLI tools (`npx skills add dotnet-multitenant-strategy-factory`).

---

## 2. Working Reference Example (`examples/InvoiceProcessing/`)

A complete, self-contained .NET 8+ sample showing how the Strategy and Factory patterns work together without `switch` statements or `TenantId` branching:

* **`examples/InvoiceProcessing/InvoiceStrategies.cs`:** Defines the `IInvoiceProcessingStrategy` contract, input/output records (`InvoiceRequest`, `InvoiceResult`), and two capability-named policy implementations (`StandardInvoiceStrategy` for 5% flat tax and `StrictEnterpriseInvoiceStrategy` for 20% VAT with VP approval thresholds).
* **`examples/InvoiceProcessing/InvoiceStrategyFactory.cs`:** Defines `ITenantContext` (exposing `InvoiceRuleKey` loaded from tenant metadata) and `InvoiceStrategyFactory`, which uses `IServiceProvider.GetKeyedService<IInvoiceProcessingStrategy>()` to resolve the active strategy with a safe fallback to `"Standard"`.
* **`examples/InvoiceProcessing/InvoiceService.cs`:** The core application service. It injects only `IInvoiceStrategyFactory` and calls `strategy.ProcessAsync()`, staying completely unaware of which tenant or rule is running.
* **`examples/InvoiceProcessing/Program.cs`:** Demonstrates .NET 8+ `AddKeyedScoped` registration, scoped tenant context setup, and executing a sample invoice through `InvoiceService`.

---

## 3. Parameterized Code Templates (`templates/`)

Reusable C# templates (`{{Namespace}}` and `{{Capability}}` placeholders) that AI agents copy and adapt into target repositories:

* **`templates/StrategyContract.cs.template`:** Scaffolds a new `I{{Capability}}Strategy` interface alongside starter `Standard` and `StrictEnterprise` policy classes.
* **`templates/StrategyFactory.cs.template`:** Scaffolds `ITenantPolicyContext`, `I{{Capability}}StrategyFactory`, and a keyed DI factory supporting both **default fallback** (`failClosed: false`) and **fail-closed** (`failClosed: true`, throwing `UnconfiguredTenantRuleException`) modes.
* **`templates/RulePipeline.cs.template`:** Implements **Tier 2** composable pipelines (`IRuleStep<TContext>` and `RulePipeline<TContext>`), resolving and running an ordered list of keyed validation or workflow steps per tenant.
* **`templates/ServiceCollectionExtensions.cs.template`:** Provides a clean `AddTenantBusinessRules()` extension method to group all keyed strategy, factory, and pipeline registrations in one place.

---

## 4. Automated Guardrail Tests (`tests/`)

Test templates that enforce architectural boundaries automatically in CI:

* **`tests/StrategyRegistrationTests.cs.template`:** Uses reflection against the DI `ServiceCollection` to fail the build if a developer adds a new `I{{Capability}}Strategy` class without registering a DI key for it, or if the `"Standard"` fallback key is missing.
* **`tests/TenantArchitectureTests.cs.template`:** Uses `NetArchTest.Rules` to fail the build if any class in `*.Services` directly references `ITenantPolicyContext` or if any strategy class name starts with `Tenant` (preventing customer-specific class sprawl).

---

## 5. How the Request Flow Connects These Files

```text
Incoming Request
  └─> Tenant Resolution Middleware populates ITenantContext (TenantId + InvoiceRuleKey)
        └─> InvoiceService.SubmitInvoiceAsync()
              └─> InvoiceStrategyFactory.GetStrategy()
                    ├─> Looks up keyed IInvoiceProcessingStrategy(InvoiceRuleKey) in DI
                    └─> Falls back to "Standard" (or throws if failClosed = true)
                          └─> Strategy.ProcessAsync() executes tenant-specific business rule
```
