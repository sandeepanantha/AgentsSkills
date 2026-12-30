using Microsoft.Extensions.DependencyInjection;

namespace MultiTenantDemo.InvoiceProcessing;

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

public sealed class InvoiceStrategyFactory(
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
