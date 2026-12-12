using Duende.AccessTokenManagement.OpenIdConnect;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace HyRest.DependencyInjection;

/// <summary>Registers HyRest apps with an <see cref="IServiceCollection"/>.</summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers a singleton <see cref="OnBaseApp"/> that signs in as <paramref name="credentials"/>.
    /// The app starts its OnBase session the first time it is resolved.
    /// </summary>
    public static IServiceCollection AddHylandApp(this IServiceCollection sc, HylandClientOptions options, IAuthenticationCredentials credentials)
        => sc.AddHylandApp<OnBaseApp>(options, credentials);

    /// <summary>
    /// Registers a singleton <see cref="OnBaseApp"/> that signs in as <paramref name="credentials"/>.
    /// <paramref name="optionsAction"/> configures the client options.
    /// </summary>
    public static IServiceCollection AddHylandApp(this IServiceCollection sc,
        IAuthenticationCredentials credentials, Action<IAuthenticationCredentials, IHylandClientOptions> optionsAction)
        => sc.AddHylandApp<OnBaseApp>(Configure(credentials, optionsAction), credentials);

    /// <summary>
    /// Registers a scoped <see cref="OnBaseScopedApp"/> that signs in as <paramref name="credentials"/>.
    /// Each scope's app disconnects when the scope ends.
    /// </summary>
    /// <remarks>
    /// All scopes share the one OnBase session of the shared identity, so a scope that ends disconnects it for
    /// scopes still running; they reconnect on their next request. Prefer a singleton app for services that
    /// handle concurrent requests.
    /// </remarks>
    public static IServiceCollection AddHylandScopedApp(this IServiceCollection sc, HylandClientOptions options, IAuthenticationCredentials credentials)
        => sc.AddHylandApp<OnBaseScopedApp>(options, credentials);

    /// <inheritdoc cref="AddHylandScopedApp(IServiceCollection, HylandClientOptions, IAuthenticationCredentials)"/>
    public static IServiceCollection AddHylandScopedApp(this IServiceCollection sc,
        IAuthenticationCredentials credentials, Action<IAuthenticationCredentials, IHylandClientOptions> optionsAction)
        => sc.AddHylandApp<OnBaseScopedApp>(Configure(credentials, optionsAction), credentials);

    private static IServiceCollection AddHylandApp<T>(this IServiceCollection sc, HylandClientOptions options, IAuthenticationCredentials credentials)
        where T : class, IOnBaseApp
    {
        OnBaseClientFactory.RegisterBasicAuthServices(sc, options, credentials);
        OnBaseAppBuilder.RegisterAppServices<T>(sc, options);
        return sc;
    }

    private static HylandClientOptions Configure(IAuthenticationCredentials credentials, Action<IAuthenticationCredentials, IHylandClientOptions> optionsAction)
    {
        var options = new HylandClientOptions();
        optionsAction(credentials, options);
        return options;
    }

    /// <summary>
    /// Registers an app that acts for the signed-in user of an ASP.NET Core application, using OpenID Connect
    /// sign-in with Hyland Identity Server and Duende access token management.
    /// </summary>
    /// <remarks>
    /// Every user gets their own OnBase session (see <see cref="PerUserSessionCookieStore"/>) and their own token.
    /// Use <see cref="OnBaseScopedApp"/> for <typeparamref name="T"/> so each request's app is disposed with the request.
    /// </remarks>
    public static IServiceCollection AddOpenIdHylandApp<T>(this IServiceCollection sc, HylandClientOptions options, OpenIdCredentials credentials,
        Action<OpenIdConnectOptions> authOptions) where T : class, IOnBaseApp
    {
        sc.AddHylandAuthentication(authOptions);
        sc.AddOpenIdConnectAccessTokenManagement();
        sc.AddAuthorization();
        sc.AddHttpContextAccessor();
        sc.TryAddSingleton(options);
        sc.TryAddSingleton<IAuthenticationCredentials>(credentials);
        sc.TryAddSingleton<ISessionCookieStore, PerUserSessionCookieStore>();

        sc.AddUserAccessTokenHttpClient<HylandOpenIdAuthClient>(null, (sp, client) => client.BaseAddress = new Uri(options.IdsBaseUrl));
        sc.TryAddSingleton<IHylandAuthClient>(sp => sp.GetRequiredService<HylandOpenIdAuthClient>()
            .WithCredentials(credentials)
            .WithContextAccessor(sp.GetRequiredService<IHttpContextAccessor>()));
        OnBaseClientFactory.AddOnBaseApiClient(sc, options).AddUserAccessTokenHandler();

        OnBaseAppBuilder.RegisterAppServices<T>(sc, options);
        return sc;
    }

    /// <summary>Adds cookie authentication with an OpenID Connect challenge against Hyland Identity Server.</summary>
    public static AuthenticationBuilder AddHylandAuthentication(this IServiceCollection services, Action<OpenIdConnectOptions> authOptions)
        => services.AddAuthentication(HylandAuthenticationDefaults.DefaultCookieScheme)
        .AddCookie(options =>
        {
            options.Cookie.Name = HylandAuthenticationDefaults.DefaultCookieScheme;
            options.Events.OnSigningOut = async e => { await e.HttpContext.RevokeRefreshTokenAsync(); };
        })
        .AddOpenIdConnect(HylandAuthenticationDefaults.AuthenticationScheme, authOptions);

    /// <summary>Resolves the singleton <see cref="OnBaseApp"/>.</summary>
    public static OnBaseApp GetOnBaseApp(this IHost host)
        => host.Services.GetRequiredService<OnBaseApp>();

    /// <summary>
    /// Creates a scope and resolves its <see cref="OnBaseScopedApp"/>. Dispose the returned scope when done;
    /// that disposes the app, which disconnects its session.
    /// </summary>
    public static AsyncServiceScope CreateOnBaseScope(this IHost host, out OnBaseScopedApp app)
    {
        var scope = host.Services.CreateAsyncScope();
        app = scope.ServiceProvider.GetRequiredService<OnBaseScopedApp>();
        return scope;
    }
}
