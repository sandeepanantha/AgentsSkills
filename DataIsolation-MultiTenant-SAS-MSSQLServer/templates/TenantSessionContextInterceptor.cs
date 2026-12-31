// Single place for SESSION_CONTEXT binding. Set on open, clear on close.
// No manual sp_set_session_context outside this class.
// Source of truth: the DAL unseals the envelope once and passes the
// TenantId here. The interceptor never unseals — it only binds.
using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Diagnostics;

public sealed class TenantSessionContextInterceptor : DbConnectionInterceptor
{
    private readonly Guid _tenantId;

    public TenantSessionContextInterceptor(Guid tenantId)
    {
        if (tenantId == Guid.Empty)
            throw new InvalidOperationException("TenantId is mandatory — fail closed.");
        _tenantId = tenantId;
    }

    public override async ValueTask<InterceptionResult<int>> ConnectionOpenedAsync(
        DbConnection dbConnection, InterceptionData<int> data, CancellationToken ct)
    {
        using var cmd = dbConnection.CreateCommand();
        cmd.CommandText = "EXEC sp_set_session_context @key = N'TenantId', @value = @tenantId, @read_only = 1";
        cmd.Parameters.Add(new SqlParameter("@tenantId", _tenantId));
        await cmd.ExecuteNonQueryAsync(ct);
        return await base.ConnectionOpenedAsync(dbConnection, data, ct);
    }

    public override void ConnectionClosed(DbConnection dbConnection, InterceptionData data)
    {
        using var cmd = dbConnection.CreateCommand();
        cmd.CommandText = "EXEC sp_reset_session_context @key = N'TenantId'";
        cmd.ExecuteNonQuery();
        base.ConnectionClosed(dbConnection, data);
    }
}
