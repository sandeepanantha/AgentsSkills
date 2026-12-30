namespace MultiTenantDemo.InvoiceProcessing;

public record InvoiceRequest(decimal Subtotal, string CountryCode);
public record InvoiceResult(decimal Total, string ApprovalStatus);

// 1. THE STRATEGY INTERFACE
public interface IInvoiceProcessingStrategy
{
    Task<InvoiceResult> ProcessAsync(InvoiceRequest request, CancellationToken ct = default);
}

// 2. CONCRETE STRATEGIES (Named by business rule, not TenantId)
public sealed class StandardInvoiceStrategy : IInvoiceProcessingStrategy
{
    public Task<InvoiceResult> ProcessAsync(InvoiceRequest request, CancellationToken ct = default)
    {
        var total = request.Subtotal * 1.05m; // 5% flat tax
        return Task.FromResult(new InvoiceResult(total, "AutoApproved"));
    }
}

public sealed class StrictEnterpriseInvoiceStrategy : IInvoiceProcessingStrategy
{
    public Task<InvoiceResult> ProcessAsync(InvoiceRequest request, CancellationToken ct = default)
    {
        var total = request.Subtotal * 1.20m; // 20% VAT
        var status = total > 10_000m ? "RequiresVPApproval" : "ManagerApproved";
        return Task.FromResult(new InvoiceResult(total, status));
    }
}
