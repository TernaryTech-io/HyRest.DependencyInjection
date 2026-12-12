using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace HyRest.DependencyInjection;

/// <summary>Middleware for apps that sign users in through Hyland Identity Server.</summary>
public static class HylandAppServiceExtensions
{       
    /// <summary>Adds authentication and authorization middleware, in that order.</summary>
    public static WebApplication UseHylandAuthentication(this WebApplication web)
    {
        web.UseAuthentication();
        web.UseAuthorization();
        web.MapGet($"account/login", (HttpContext context) =>
        {            
            var properties = new AuthenticationProperties
            {
                RedirectUri = $"/account/authorized",
            };
            return Results.Challenge(properties, new[] { HylandAuthenticationDefaults.AuthenticationScheme });
        });

        web.MapGet($"account/logout", async (HttpContext context) =>
        {
            //await context.SignOutAsync(HylandAuthenticationDefaults.AuthenticationScheme);
            await context.SignOutAsync(HylandAuthenticationDefaults.AuthenticationScheme,
                new AuthenticationProperties { RedirectUri = "/" });
        });
        web.MapGet($"account/authorized", async (HttpContext context) =>
        {
            if (context.User?.Identity?.IsAuthenticated != true)
                return Results.Unauthorized();            
            return Results.Ok($"Authentication Successful. You can close this window.");
        }).RequireAuthorization();  
        return web;
    }
}
