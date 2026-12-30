using Microsoft.Extensions.DependencyInjection;
using MultiTenantDemo.InvoiceProcessing;

var services = new ServiceCollection();

// 4. DI REGISTRATION (.NET 8+ Keyed Services)
services.AddKeyedScoped<IInvoiceProcessingStrategy, StandardInvoiceStrategy>("Standard");
services.AddKeyedScoped<IInvoiceProcessingStrategy, StrictEnterpriseInvoiceStrategy>("StrictEnterprise");
services.AddScoped<IInvoiceStrategyFactory, InvoiceStrategyFactory>();
services.AddScoped<InvoiceService>();

// Simulated per-request tenant context (typically populated via middleware/claims)
services.AddScoped<ITenantContext>(_ => new SampleTenantContext("tenant-acme", "StrictEnterprise"));

await using var provider = services.BuildServiceProvider();
using var scope = provider.CreateScope();

var invoiceService = scope.ServiceProvider.GetRequiredService<InvoiceService>();
var result = await invoiceService.SubmitInvoiceAsync(new InvoiceRequest(12_000m, "DE"));

Console.WriteLine($"Total: {result.Total:C}, Status: {result.ApprovalStatus}");

file sealed record SampleTenantContext(string TenantId, string InvoiceRuleKey) : ITenantContext;
