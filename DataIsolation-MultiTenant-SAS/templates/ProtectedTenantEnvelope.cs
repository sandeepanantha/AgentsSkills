// SealedTenantContext: only the DAL unseals. Controllers pass it through.
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

public sealed record SealedTenantContext(string Envelope);

public interface ITenantContextAccessor
{
    SealedTenantContext? Current { get; set; }
}

public sealed class TenantContextAccessor : ITenantContextAccessor
{
    private readonly AsyncLocal<SealedTenantContext?> _local = new();
    public SealedTenantContext? Current { get => _local.Value; set => _local.Value = value; }
}

public sealed class TenantEnvelopeProtector
{
    private readonly IDataProtectionProvider _provider;

    public TenantEnvelopeProtector(IDataProtectionProvider provider) => _provider = provider;

    public SealedTenantContext Seal(Guid tenantId, string userId, string correlationId)
    {
        if (tenantId == Guid.Empty)
            throw new InvalidOperationException("TenantId is mandatory in the envelope.");
        var protector = _provider.CreateProtector("TenantIsolation.Envelope.v1")
            .ToTimeLimitedDataProtector(TimeSpan.FromMinutes(15));
        var payload = $"{tenantId}|{userId}|{correlationId}";
        return new SealedTenantContext(protector.Protect(payload));
    }

    // DAL only. Throws on tampered/expired envelopes (fail-closed).
    public (Guid TenantId, string UserId, string CorrelationId) Unseal(SealedTenantContext sealed)
    {
        var protector = _provider.CreateProtector("TenantIsolation.Envelope.v1")
            .ToTimeLimitedDataProtector(TimeSpan.FromMinutes(15));
        var parts = protector.Unprotect(sealed.Envelope).Split('|');
        var tenantId = Guid.Parse(parts[0]);
        if (tenantId == Guid.Empty)
            throw new InvalidOperationException("TenantId is mandatory in the envelope.");
        return (tenantId, parts[1], parts[2]);
    }
}
