// DAL assembly only. No sealed context -> throw. No SP / dynamic SQL, period.
// Bulk insert only when scoped to a single tenant (session TenantId).
// DAL unsealing is the source of truth: unseal once here, pass the Guid
// to the interceptor and to AppDbContext. Interceptors never unseal.
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

public interface ITenantDataAccess
{
    Task<T> QueryAsync<T>(SealedTenantContext sealed, Func<AppDbContext, Task<T>> query, CancellationToken ct);
}

public sealed class TenantDataAccess : ITenantDataAccess
{
    private readonly TenantEnvelopeProtector _protector;
    private readonly string _connectionString;

    public TenantDataAccess(TenantEnvelopeProtector protector, string connectionString)
    {
        _protector = protector;
        _connectionString = connectionString;
    }

    public async Task<T> QueryAsync<T>(SealedTenantContext sealed, Func<AppDbContext, Task<T>> query, CancellationToken ct)
    {
        if (sealed is null)
            throw new InvalidOperationException("No sealed tenant context — fail closed.");
        // Unseal once — this is the source of truth for the TenantId.
        var (tenantId, _, _) = _protector.Unseal(sealed);
        var interceptor = new TenantSessionContextInterceptor(tenantId);
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(_connectionString)
            .AddInterceptors(interceptor)
            .Options;
        using var context = new AppDbContext(options, tenantId);
        return await query(context);
    }
}

internal sealed class AppDbContext : DbContext
{
    private readonly Guid _tenantId;

    internal AppDbContext(DbContextOptions<AppDbContext> options, Guid tenantId) : base(options)
    {
        if (tenantId == Guid.Empty)
            throw new InvalidOperationException("TenantId is mandatory — fail closed.");
        _tenantId = tenantId;
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // HasQueryFilter for defence-in-depth; RLS is authoritative.
        modelBuilder.Entity<Order>().HasQueryFilter(e => e.TenantId == _tenantId);
    }
}

internal sealed class Order
{
    public Guid TenantId { get; set; }
    public bool IsDeleted { get; set; }
}

internal static class SqlFactory
{
    internal static SqlConnection Create() => new("...connection string...");
}
