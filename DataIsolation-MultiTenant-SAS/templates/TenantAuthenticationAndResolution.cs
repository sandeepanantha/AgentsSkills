// ITenantResolver: AuthN (JWT) is separate from tenant resolution.
// Claim -> Guid mapping lives in Tenants table; membership in TenantMemberships.
using Microsoft.Extensions.Caching.Memory;

public interface ITenantResolver
{
    // isSwitch: bypass the membership cache and always hit the DB.
    // Normal requests may use the short membership cache; switches and
    // writes must not. Claim -> Guid mapping is cached separately.
    Task<Guid> ResolveAsync(string sub, string? claimValue, CancellationToken ct, bool isSwitch = false);
}

public sealed class TenantResolver : ITenantResolver
{
    private readonly IDbTenantLookup _db;
    private readonly IMemoryCache _cache;

    public TenantResolver(IDbTenantLookup db, IMemoryCache cache)
    {
        _db = db;
        _cache = cache;
    }

    public async Task<Guid> ResolveAsync(string sub, string? claimValue, CancellationToken ct, bool isSwitch = false)
    {
        if (string.IsNullOrWhiteSpace(claimValue))
            throw new InvalidOperationException("Missing tenant claim.");

        // Cache the claim -> Guid mapping only (Tenants table, rarely changes).
        // Membership is never served from cache on a switch or write.
        if (!_cache.TryGetValue<Guid>($"mapping:{claimValue}", out var tenantId))
        {
            tenantId = await _db.LookupTenantIdAsync(claimValue, ct)
                ?? throw new InvalidOperationException("Unknown tenant claim.");
            _cache.Set($"mapping:{claimValue}", tenantId,
                new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5) });
        }

        if (isSwitch || !_cache.TryGetValue<bool>($"membership:{sub}:{tenantId}", out var active) || !active)
        {
            if (!await _db.HasActiveMembershipAsync(sub, tenantId, ct))
                throw new InvalidOperationException("Tenant membership revoked or inactive.");
            _cache.Set($"membership:{sub}:{tenantId}", true,
                new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5) });
        }
        return tenantId;
    }
}

public interface IDbTenantLookup
{
    Task<Guid?> LookupTenantIdAsync(string claimValue, CancellationToken ct);
    Task<bool> HasActiveMembershipAsync(string sub, Guid tenantId, CancellationToken ct);
}
