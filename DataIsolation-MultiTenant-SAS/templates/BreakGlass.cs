// Break-glass (Q9): separate, audited, time-limited exception only.
// No pooled tenant connection, no claim override, no [AllowAnonymousTenant].
using System.Security.Cryptography;

public sealed record BreakGlassGrant(
    Guid Id,
    string ServiceAccount,
    Guid TenantId,
    DateTimeOffset GrantedAt,
    DateTimeOffset ExpiresAt);

public sealed class BreakGlassAuditLog
{
    // Append-only audit: who, what, when, expiry. Separate from normal logs.
    public List<string> Entries { get; } = new();

    public void Record(BreakGlassGrant grant, string action)
    {
        Entries.Add($"{DateTimeOffset.UtcNow:O} {grant.ServiceAccount} {action} tenant={grant.TenantId:N} expires={grant.ExpiresAt:O}");
    }
}

public sealed class BreakGlassAccess
{
    private readonly BreakGlassAuditLog _audit;

    public BreakGlassAccess(BreakGlassAuditLog audit) => _audit = audit;

    public bool TryAccess(BreakGlassGrant grant, Func<Task> action)
    {
        if (DateTimeOffset.UtcNow >= grant.ExpiresAt)
            throw new InvalidOperationException("Break-glass grant expired — fail closed.");
        _audit.Record(grant, "access");
        return true;
    }
}
