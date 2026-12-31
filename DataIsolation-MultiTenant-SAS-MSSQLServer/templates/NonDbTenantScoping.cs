// Tenant scoping for stores where RLS does not apply (Q23).
// Fail-closed: no TenantId => no access.
public static class TenantScoping
{
    public static string CacheKey(Guid tenantId, string key)
    {
        if (tenantId == Guid.Empty)
            throw new InvalidOperationException("TenantId is mandatory for cache access.");
        return $"tenant:{tenantId:N}:{key}";
    }

    public static string SearchFilter(Guid tenantId)
    {
        if (tenantId == Guid.Empty)
            throw new InvalidOperationException("TenantId is mandatory for search.");
        return $"TenantId:{tenantId:N}";
    }

    public static string BlobPath(Guid tenantId, string relativePath)
    {
        if (tenantId == Guid.Empty)
            throw new InvalidOperationException("TenantId is mandatory for blob access.");
        return $"tenants/{tenantId:N}/{relativePath.TrimStart('/')}";
    }

    public static bool IsTenantScoped<T>(Guid tenantId, T record) where T : IHasTenantId
    {
        if (tenantId == Guid.Empty)
            throw new InvalidOperationException("TenantId is mandatory for exports.");
        return record.TenantId == tenantId;
    }
}

public interface IHasTenantId
{
    Guid TenantId { get; }
}
