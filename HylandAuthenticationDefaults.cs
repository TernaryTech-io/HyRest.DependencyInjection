using Microsoft.AspNetCore.Authentication.Cookies;

namespace HyRest.DependencyInjection;

/// <summary>Scheme names used by <c>AddHylandAuthentication</c>.</summary>
public class HylandAuthenticationDefaults
{
    /// <summary>The OpenID Connect scheme that signs in through Hyland Identity Server.</summary>
    public const string AuthenticationScheme = "HylandIdS";
   
    /// <summary>The cookie scheme that holds the signed-in user.</summary>
    public const string DefaultCookieScheme = "Cookies";
}
