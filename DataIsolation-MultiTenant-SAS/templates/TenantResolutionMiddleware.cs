// Middleware: resolve JWT -> TenantId, seal the envelope, set the accessor.
// This is the only place ITenantContextAccessor.Current is populated.
// On failure: 403 + ProblemDetails, fail-closed. No raw TenantId from client.
using System.Security.Claims;
using Microsoft.AspNetCore.Http;

public sealed class TenantResolutionMiddleware : IMiddleware
{
    private readonly ITenantResolver _resolver;
    private readonly TenantEnvelopeProtector _protector;
    private readonly ITenantContextAccessor _accessor;

    public TenantResolutionMiddleware(
        ITenantResolver resolver,
        TenantEnvelopeProtector protector,
        ITenantContextAccessor accessor)
    {
        _resolver = resolver;
        _protector = protector;
        _accessor = accessor;
    }

    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        // Skip non-tenant endpoints (health checks etc.) explicitly opted out.
        if (context.Request.Path.StartsWith("/health", StringComparison.OrdinalIgnoreCase))
        {
            await next(context);
            return;
        }

        var user = context.User;
        if (user.Identity?.IsAuthenticated != true)
        {
            await Write403(context, "Authentication required.");
            return;
        }

        var sub = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        // Custom namespaced claim primary, org_id fallback.
        var claimValue = user.FindFirst("https://example.com/claims/tenant")?.Value
                         ?? user.FindFirst("org_id")?.Value;
        if (string.IsNullOrWhiteSpace(sub) || string.IsNullOrWhiteSpace(claimValue))
        {
            await Write403(context, "Tenant claim required.");
            return;
        }

        try
        {
            var tenantId = await _resolver.ResolveAsync(sub, claimValue, context.RequestAborted);
            var correlationId = context.TraceIdentifier;
            _accessor.Current = _protector.Seal(tenantId, sub, correlationId);
            await next(context);
        }
        catch (InvalidOperationException)
        {
            await Write403(context, "Tenant context required.");
        }
        finally
        {
            _accessor.Current = null;
        }
    }

    private static async Task Write403(HttpContext context, string detail)
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await context.Response.WriteAsync(
            $"""{{"title":"Tenant context required","status":403,"detail":"{detail}"}}""");
    }
}
