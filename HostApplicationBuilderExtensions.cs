namespace HyRest.DependencyInjection;

/// <summary>Registers HyRest apps with an <see cref="IHostApplicationBuilder"/>.</summary>
public static class HostApplicationBuilderExtensions
{
    /// <inheritdoc cref="ServiceCollectionExtensions.AddHylandApp(IServiceCollection, IAuthenticationCredentials, Action{IAuthenticationCredentials, IHylandClientOptions})"/>
    public static IHostApplicationBuilder AddHylandApp(this IHostApplicationBuilder builder, IAuthenticationCredentials credentials,
        Action<IAuthenticationCredentials, IHylandClientOptions> optionsAction)
    {
        builder.Services.AddHylandApp(credentials, optionsAction);
        return builder;
    }

    /// <inheritdoc cref="ServiceCollectionExtensions.AddHylandScopedApp(IServiceCollection, IAuthenticationCredentials, Action{IAuthenticationCredentials, IHylandClientOptions})"/>
    public static IHostApplicationBuilder AddHylandScopedApp(this IHostApplicationBuilder builder, IAuthenticationCredentials credentials,
        Action<IAuthenticationCredentials, IHylandClientOptions> optionsAction)
    {
        builder.Services.AddHylandScopedApp(credentials, optionsAction);
        return builder;
    }

    /// <summary>
    /// Registers an app that acts for the signed-in user, configuring OpenID Connect sign-in from
    /// <paramref name="credentialAction"/> and <paramref name="optionsAction"/>.
    /// </summary>
    /// <inheritdoc cref="ServiceCollectionExtensions.AddOpenIdHylandApp{T}" path="/remarks"/>
    public static IHostApplicationBuilder AddOpenIdHylandApp<T>(this IHostApplicationBuilder builder,
        Action<OpenIdCredentials> credentialAction, Action<IHylandClientOptions> optionsAction) where T : class, IOnBaseApp
    {
        var options = new HylandClientOptions();
        optionsAction(options);
        var credentials = new OpenIdCredentials();
        credentialAction(credentials);

        builder.Services.AddOpenIdHylandApp<T>(options, credentials, authOptions =>
        {
            authOptions.Authority = options.IdsBaseUrl;
            authOptions.ClientId = credentials.ClientId;
            authOptions.ClientSecret = credentials.ClientSecret;
            authOptions.CallbackPath = credentials.CallbackPath;
            authOptions.ResponseType = "code";
            authOptions.SignedOutCallbackPath = credentials.SignedOutCallbackPath;
            authOptions.SignedOutRedirectUri = credentials.SignedOutRedirectUri;
            authOptions.GetClaimsFromUserInfoEndpoint = true;
            authOptions.SaveTokens = true;
            authOptions.Scope.Clear();
            credentials.Scopes.ForEach(s => authOptions.Scope.Add(s.Value));
        });
        return builder;
    }
}
