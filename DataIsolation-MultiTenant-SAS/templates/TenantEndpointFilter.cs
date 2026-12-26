// Endpoint filter for Minimal APIs + controllers: 403 + ProblemDetails
// when ITenantContextAccessor has no resolved tenant. Health checks opt out.
using Microsoft.AspNetCore.Http;

public sealed class TenantRequiredFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(HttpContext context, HttpFunc<InvocationContext> next)
    {
        if (IsAllowAnonymousTenant(context))
            return await next.Invoke(context);

        if (context.RequestServices.GetRequiredService<ITenantContextAccessor>().Current is null)
        {
            return Results.Problem(statusCode: StatusCodes.Status403Forbidden,
                title: "Tenant context required",
                detail: "Resolve a tenant before accessing this resource.");
        }
        return await next.Invoke(context);
    }

    private static bool IsAllowAnonymousTenant(HttpContext context)
    {
        var endpoint = context.GetEndpoint();
        return endpoint?.Metadata.Any(m => m is AllowAnonymousTenantAttribute) == true;
    }
}

public sealed class AllowAnonymousTenantAttribute : Attribute { }
