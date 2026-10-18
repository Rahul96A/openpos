using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace OpenPos.Api.Auth;

/// <summary>
/// Minimal API-key gate for admin (catalog-mutating) endpoints. The caller
/// must send <c>X-Admin-Key</c> matching <c>Admin:ApiKey</c> in configuration.
///
/// If <c>Admin:ApiKey</c> is empty, the gate is OFF (open) — convenient for a
/// first local run; set a key (ideally via user-secrets) to lock it down.
/// This is a pragmatic shared-key gate, not full user auth; swap in JWT/OIDC
/// for multi-user deployments.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class AdminAuthorizeAttribute : Attribute, IAsyncActionFilter
{
    public const string HeaderName = "X-Admin-Key";

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var config = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>();
        var expected = config["Admin:ApiKey"];

        // No key configured -> gate disabled.
        if (!string.IsNullOrWhiteSpace(expected))
        {
            var provided = context.HttpContext.Request.Headers[HeaderName].FirstOrDefault();
            if (!CryptographicEquals(provided, expected))
            {
                context.Result = new ObjectResult("Missing or invalid admin key.")
                {
                    StatusCode = StatusCodes.Status401Unauthorized
                };
                return;
            }
        }

        await next();
    }

    // Constant-time comparison to avoid leaking the key via timing.
    private static bool CryptographicEquals(string? a, string? b)
    {
        if (a is null || b is null) return false;
        var ba = System.Text.Encoding.UTF8.GetBytes(a);
        var bb = System.Text.Encoding.UTF8.GetBytes(b);
        return System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(ba, bb);
    }
}
