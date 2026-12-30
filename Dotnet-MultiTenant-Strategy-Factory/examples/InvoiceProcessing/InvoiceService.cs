namespace MultiTenantDemo.InvoiceProcessing;

// 5. CORE SERVICE (Zero tenant-specific branching)
public sealed class InvoiceService(IInvoiceStrategyFactory strategyFactory)
{
    public async Task<InvoiceResult> SubmitInvoiceAsync(InvoiceRequest request, CancellationToken ct = default)
    {
        IInvoiceProcessingStrategy strategy = strategyFactory.GetStrategy();
        return await strategy.ProcessAsync(request, ct);
    }
}
