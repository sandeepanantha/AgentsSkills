---
name: dotnet-multitenant-strategy-factory
description: Enforces clean multi-tenant business rule polymorphism in shared-microservice, shared-database .NET 8+ applications using Strategy + Factory via Keyed Dependency Injection, composable pipelines, and NetArchTest guardrails.
---

# .NET Multi-Tenant Strategy & Factory (`dotnet-multitenant-strategy-factory`)

Use this skill whenever implementing, refactoring, or reviewing tenant-specific business rules, pricing, approvals, validations, or workflows in a shared-codebase, shared-database .NET 8+ application.

## Core Architectural Invariants

1. **Decouple Rules from `TenantId`:** Never name strategy classes after tenants (e.g., `TenantAOrderStrategy`) or branch on `TenantId` inside services or factories. Name strategies after the business capability or policy they implement (e.g., `StandardInvoiceStrategy`, `StrictEnterpriseInvoiceStrategy`) and resolve them using rule/capability keys stored in tenant configuration.
2. **Strategy + Factory via .NET Keyed DI:** Use .NET 8+ Keyed Dependency Injection (`AddKeyedScoped` / `GetKeyedService<T>`) wrapped inside a typed `I*StrategyFactory` resolver instead of `switch` or `if/else` blocks.
3. **Explicit Fallback vs. Fail-Closed Resolution:** Every factory must explicitly enforce either a safe default fallback (e.g., `"Standard"`) or fail closed by throwing a domain exception when a rule key is missing or unregistered (mandatory for compliance/financial rules).
4. **Composition Over Inheritance:** Prevent combinatorial subclass explosion by splitting independent rule axes (e.g., `IPricingStrategy`, `IApprovalStrategy`, `INotificationStrategy`) into separate, focused interfaces rather than deep base-class hierarchies.
5. **Tenant-Agnostic Application Services:** Core application services (`*.Services`) must depend only on `I*StrategyFactory` or `IRulePipeline<T>`—never directly on `ITenantPolicyContext` to inspect `TenantId`.

---

## Tier Selection Matrix

Choose the simplest tier that fits the requirement:

| Tier | Pattern | Use When... |
| :--- | :--- | :--- |
| **Tier 1 (Default)** | **Strategy + Keyed DI Factory** | Tenants choose among `< 15` distinct, well-defined rule variants per capability. |
| **Tier 2** | **Composable Rule Pipeline (`IRuleStep<T>`)** | Tenants mix and match multiple shared validation or workflow steps in configured order. |
| **Tier 3** | **Externalized Rules Engine (`RulesEngine` / JsonLogic)** | Hundreds of tenants customize thresholds, formulas, or expressions dynamically without code deployments. |

---

## Implementation Workflow

### Step 1: Identify Code Smells
Trigger a refactor into this pattern whenever you spot:
- `if (tenantId == "...")` or `switch (tenant.Plan)` inside business logic.
- Classes named after specific customers (`AcmeInvoiceProcessor`).
- Subclasses combining multiple behaviors (`EuVatTwoStepApprovalHandler`).

### Step 2: Define the Strategy Contract & Capability Classes
1. Define a focused `I<Capability>Strategy` interface in the Domain/Application layer (`templates/StrategyContract.cs.template`).
2. Implement concrete classes named after the **policy**, not the tenant.
3. Keep each strategy stateless or scoped to request dependencies so it is safe under `Scoped` DI lifetimes.

### Step 3: Build the Keyed Factory (Resolver)
1. Expose capability rule keys on `ITenantPolicyContext` (populated from cached tenant metadata or JWT claims during tenant resolution).
2. Implement `I<Capability>StrategyFactory` using `IServiceProvider.GetKeyedService<T>()` (`templates/StrategyFactory.cs.template`).
3. Explicitly choose between:
   - **Fallback mode:** Falls back to `"Standard"` when `RuleKey` is null or unrecognized.
   - **Fail-closed mode:** Throws `UnconfiguredTenantRuleException` if `RuleKey` is missing or invalid.

### Step 4: Use Composable Pipelines for Multi-Step Rules (Tier 2)
When a tenant executes an ordered list of independent checks (e.g., `["CreditLimitCheck", "SanctionsCheck", "ManagerApproval"]`), register keyed `IRuleStep<TContext>` implementations and execute them sequentially via `RulePipeline<TContext>` (`templates/RulePipeline.cs.template`).

### Step 5: Wire Up DI & Architecture Guardrails
1. Group all keyed registrations in `ServiceCollectionExtensions.cs` (`templates/ServiceCollectionExtensions.cs.template`).
2. Add reflection-based registration tests (`tests/StrategyRegistrationTests.cs.template`) so every `I*Strategy` implementation is guaranteed to have a DI key.
3. Add `NetArchTest` rules (`tests/TenantArchitectureTests.cs.template`) to block `ITenantPolicyContext` dependencies inside `*.Services` and reject `Tenant*`-prefixed strategy class names.

---

## Anti-Patterns to Reject

- **Hardcoded `TenantId` switches:** Breaks open/closed principle and requires deployments per customer onboarding.
- **Captive dependencies:** Never register a `Scoped` strategy (or a strategy injecting a `Scoped` `DbContext`) as `AddKeyedSingleton`.
- **Silent fallback on compliance rules:** Never silently fall back to `"Standard"` for tax, regulatory, or data-retention rules—fail closed instead.
