# C# (.NET 8+) Example: Factory + Strategy Patterns Combined

Here is a **C# (.NET 8+) example combining Factory + Strategy** using **Keyed Dependency Injection**, where strategies are mapped to **rule/policy names** rather than hardcoded `TenantId`s—avoiding class explosion while keeping your core service completely tenant-agnostic.

---

## 1. Define the Strategy Contract & Concrete Rules

Instead of naming classes `TenantAInvoiceStrategy`, name them after the **business rule** they implement so multiple tenants can share them.

```csharp
public record InvoiceRequest(decimal Subtotal, string CountryCode);
public record InvoiceResult(decimal Total, string ApprovalStatus);

// 1. THE STRATEGY INTERFACE
public interface IInvoiceProcessingStrategy
{
    Task<InvoiceResult> ProcessAsync(InvoiceRequest request, CancellationToken ct = default);
}

// 2. CONCRETE STRATEGIES (Named by rule, not TenantId)
public class StandardInvoiceStrategy : IInvoiceProcessingStrategy
{
    public Task<InvoiceResult> ProcessAsync(InvoiceRequest request, CancellationToken ct = default)
    {
        var total = request.Subtotal * 1.05m; // 5% flat tax
        return Task.FromResult(new InvoiceResult(total, "AutoApproved"));
    }
}

public class StrictEnterpriseInvoiceStrategy : IInvoiceProcessingStrategy
{
    public Task<InvoiceResult> ProcessAsync(InvoiceRequest request, CancellationToken ct = default)
    {
        var total = request.Subtotal * 1.20m; // 20% VAT
        var status = total > 10_000m ? "RequiresVPApproval" : "ManagerApproved";
        return Task.FromResult(new InvoiceResult(total, status));
    }
}
```

---

## 2. Build the Factory (Resolver) with Safe Fallback

The Factory reads the tenant's configured rule key (from your tenant context or cached tenant metadata) and resolves the matching strategy from DI, falling back to `"Standard"` if unconfigured.

```csharp
public interface ITenantContext
{
    string TenantId { get; }
    string InvoiceRuleKey { get; } // Loaded from DB/cache per tenant (e.g., "Standard", "StrictEnterprise")
}

// 3. THE FACTORY
public interface IInvoiceStrategyFactory
{
    IInvoiceProcessingStrategy GetStrategy();
}

public class InvoiceStrategyFactory(
    ITenantContext tenantContext,
    IServiceProvider serviceProvider) : IInvoiceStrategyFactory
{
    public IInvoiceProcessingStrategy GetStrategy()
    {
        // Resolve by capability/rule key, falling back to "Standard" if null or unknown
        return serviceProvider.GetKeyedService<IInvoiceProcessingStrategy>(tenantContext.InvoiceRuleKey)
               ?? serviceProvider.GetRequiredKeyedService<IInvoiceProcessingStrategy>("Standard");
    }
}
```

---

## 3. Wire Up DI and Call from Your Core Service

Your application service depends only on the factory, staying completely unaware of which tenant or rule is executing.

```csharp
// 4. PROGRAM.CS REGISTRATION (.NET 8+ Keyed Services)
builder.Services.AddKeyedScoped<IInvoiceProcessingStrategy, StandardInvoiceStrategy>("Standard");
builder.Services.AddKeyedScoped<IInvoiceProcessingStrategy, StrictEnterpriseInvoiceStrategy>("StrictEnterprise");
builder.Services.AddScoped<IInvoiceStrategyFactory, InvoiceStrategyFactory>();
builder.Services.AddScoped<InvoiceService>();

// 5. CORE SERVICE (Zero tenant-specific branching)
public class InvoiceService(IInvoiceStrategyFactory strategyFactory)
{
    public async Task<InvoiceResult> SubmitInvoiceAsync(InvoiceRequest request, CancellationToken ct)
    {
        IInvoiceProcessingStrategy strategy = strategyFactory.GetStrategy();
        return await strategy.ProcessAsync(request, ct);
    }
}
```

---

## 4. Why This Structure Works Well in Shared-DB Multi-Tenant Systems

* **No `switch` maintenance:** Adding a new rule variant only requires creating a new class and registering one `AddKeyedScoped` line—existing code stays untouched.
* **Tenant-to-rule decoupling:** Tenant A and Tenant B can both point to `"StrictEnterprise"` in your `Tenants` table without duplicating code, and you can switch a tenant's behavior via a database config update.
* **Easy composition:** If a tenant later needs different tax rules *and* different notification rules, you simply introduce a second small interface (`INotificationStrategy` + `INotificationStrategyFactory`) rather than creating subclass permutations.
