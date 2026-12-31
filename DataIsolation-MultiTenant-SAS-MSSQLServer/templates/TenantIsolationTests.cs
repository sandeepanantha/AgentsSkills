// Two-tenant integration tests + fail-closed negatives. See SKILL.md Step 9.
using Microsoft.AspNetCore.Mvc;

public sealed class TenantIsolationTests
{
    [Fact]
    public async Task TenantA_CannotSeeTenantB()
    {
        // Arrange: seed A and B. Act: query as A. Assert: only A's rows.
    }

    [Fact]
    public async Task MissingContext_Throws()
    {
        // DAL call with no SealedTenantContext must throw, never fail open.
    }

    [Fact]
    public async Task CrossTenantUpdate_IsBlocked()
    {
        // UPDATE changing TenantId / INSERT with another tenant's id is blocked.
    }

    [Fact]
    public async Task SwitchAfterRevocation_FailsClosed()
    {
        // Resolve with isSwitch: true after revoking membership must throw
        // even if a membership cache entry still exists.
    }

    [Fact]
    public async Task MissingTenant_Returns403ProblemDetails()
    {
        // Endpoint without resolved tenant returns 403 ProblemDetails.
    }
}
