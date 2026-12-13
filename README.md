# HyRest.DependencyInjection

Registers HyRest in a .NET generic host or ASP.NET Core application.

## Overview

The core [HyRest](../HyRest/) package can build an `OnBaseApp` on its own through `OnBaseAppBuilder`. This package
registers HyRest into *your* `IServiceCollection` instead, so the app shares your container, logging and configuration,
and you inject it like any other service.

It supports three ways of signing in to OnBase:

| Registration | Lifetime | Signs in as | Best for |
| --- | --- | --- | --- |
| `AddHylandApp` | Singleton `OnBaseApp` | One fixed user | Services, workers, integrations |
| `AddHylandScopedApp` | Scoped `OnBaseScopedApp` | One fixed user | Short units of work that should disconnect when done |
| `AddOpenIdHylandApp<T>` | Per `T` | The signed-in user of a web app | ASP.NET Core apps where each user works as themselves |

## Installation

```bash
dotnet add package HyRest.DependencyInjection
```

It targets .NET 10 and brings in HyRest.

## A service that signs in as one user

Register a singleton `OnBaseApp` with `AddHylandApp`. HyRest uses the logging providers you have already configured.

```csharp
using HyRest.DependencyInjection;

var builder = Host.CreateApplicationBuilder(args);

var credentials = AuthenticationCredentials.CreateUserCredentials(
    builder.Configuration["OnBase:Username"],
    builder.Configuration["OnBase:Password"],
    builder.Configuration["OnBase:ClientId"],
    builder.Configuration["OnBase:ClientSecret"]);

builder.AddHylandApp(credentials, (creds, options) =>
{
    options.IdsBaseUrl = "https://your-server/IdentityServer";
    options.ApiBaseUrl = "https://your-server/ApiServer";
    options.UseQueryMetering = false;
});

builder.Services.AddHostedService<InvoiceWorker>();

using var host = builder.Build();
await host.RunAsync();
```

Then inject `OnBaseApp` wherever you need it:

```csharp
public sealed class InvoiceWorker(OnBaseApp onBase, ILogger<InvoiceWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var document = await onBase.Core.GetDocumentByIdAsync(12345, stoppingToken);
        logger.LogInformation("Found {Name}", document?.Name);
    }
}
```

The singleton opens its OnBase session the first time it is used and keeps it for the life of the host. You can also
resolve it directly with `host.GetOnBaseApp()`.

If you already have a `HylandClientOptions` object, use the `IServiceCollection` overload:

```csharp
builder.Services.AddHylandApp(new HylandClientOptions
{
    IdsBaseUrl = "https://your-server/IdentityServer",
    ApiBaseUrl = "https://your-server/ApiServer",
    RequestTimeOut = 180
}, credentials);
```

## Scoped apps

`AddHylandScopedApp` registers an `OnBaseScopedApp` per scope. In ASP.NET Core that means one per request. Each app
disconnects its session when its scope ends.

```csharp
builder.AddHylandScopedApp(credentials, (creds, options) =>
{
    options.IdsBaseUrl = "https://your-server/IdentityServer";
    options.ApiBaseUrl = "https://your-server/ApiServer";
});
```

Outside a request, `CreateOnBaseScope` creates a scope and resolves its app. Disposing the scope disposes the app.

```csharp
await using (host.CreateOnBaseScope(out var onBase))
{
    var queue = onBase.Workflow.Queues["Review"];
    // ...
}   // the session disconnects here
```

> All scoped apps from one container sign in as the same user and share one OnBase session. A scope that ends
> disconnects it for scopes still running, which then reconnect on their next request. Prefer the singleton app for
> services that handle concurrent requests.

## Web apps where users sign in with Hyland Identity Server

`AddOpenIdHylandApp<T>` makes HyRest act for the signed-in user of an ASP.NET Core application. Users sign in through
Hyland Identity Server with OpenID Connect. [Duende Access Token Management](https://docs.duendesoftware.com/accesstokenmanagement/)
stores and refreshes each user's token, and every user gets their own OnBase session.

```csharp
using HyRest.DependencyInjection;

var builder = WebApplication.CreateBuilder(args);

builder.AddOpenIdHylandApp<OnBaseScopedApp>(
    credentials =>
    {
        credentials.ClientId = builder.Configuration["OnBase:ClientId"];
        credentials.ClientSecret = builder.Configuration["OnBase:ClientSecret"];
    },
    options =>
    {
        options.IdsBaseUrl = "https://your-server/IdentityServer";
        options.ApiBaseUrl = "https://your-server/ApiServer";
    });

var app = builder.Build();
app.UseHylandAuthentication();

app.MapGet("/documents/{id:long}", async (long id, OnBaseScopedApp onBase) =>
        await onBase.Core.GetDocumentByIdAsync(id) is { } document
            ? Results.Ok(new { document.Id, document.Name })
            : Results.NotFound())
    .RequireAuthorization();

app.Run();
```

Use `OnBaseScopedApp` for `T`, so each request gets its own app and disposes it when the request ends.

### What it sets up

`AddOpenIdHylandApp` registers:

- cookie authentication (scheme `Cookies`) with an OpenID Connect challenge (scheme `HylandIdS`). Both names are in
  `HylandAuthenticationDefaults`.
- OpenID Connect access token management, so HyRest's API calls carry the user's token.
- authorization and `IHttpContextAccessor`.
- a per-user session cookie store, so users never share an OnBase session.

When signing out, the user's refresh token is revoked.

The builder overload configures OpenID Connect from `OpenIdCredentials`:

| `OpenIdCredentials` property | Default | Used as |
| --- | --- | --- |
| `ClientId`, `ClientSecret` | none | The Identity Server client |
| `CallbackPath` | `/signin-oidc` | Where Identity Server returns after sign-in |
| `SignedOutCallbackPath` | `/signout-callback-oidc` | Where Identity Server returns after sign-out |
| `SignedOutRedirectUri` | `/` | Where the user lands after sign-out |
| `Scopes` | `openid`, `evolution`, `profile`, `profile.onbase` | The scopes requested |

Register both callback paths as redirect URIs on the Identity Server client. To set the `OpenIdConnectOptions`
yourself, call the `IServiceCollection` overload, `AddOpenIdHylandApp<T>(options, credentials, authOptions => ...)`.

### `UseHylandAuthentication`

`app.UseHylandAuthentication()` adds the authentication and authorization middleware, in that order. It also maps
three endpoints:

| Endpoint | Does |
| --- | --- |
| `GET /account/login` | Starts sign-in with Hyland Identity Server, then returns to `/account/authorized` |
| `GET /account/logout` | Signs the user out of Identity Server and returns to `/` |
| `GET /account/authorized` | Confirms the sign-in; requires an authenticated user |

## API summary

| Method | On | Registers |
| --- | --- | --- |
| `AddHylandApp(credentials, optionsAction)` | `IHostApplicationBuilder`, `IServiceCollection` | Singleton `OnBaseApp` |
| `AddHylandApp(options, credentials)` | `IServiceCollection` | Singleton `OnBaseApp` |
| `AddHylandScopedApp(credentials, optionsAction)` | `IHostApplicationBuilder`, `IServiceCollection` | Scoped `OnBaseScopedApp` |
| `AddHylandScopedApp(options, credentials)` | `IServiceCollection` | Scoped `OnBaseScopedApp` |
| `AddOpenIdHylandApp<T>(credentialAction, optionsAction)` | `IHostApplicationBuilder` | OpenID sign-in and `T` |
| `AddOpenIdHylandApp<T>(options, credentials, authOptions)` | `IServiceCollection` | OpenID sign-in and `T` |
| `AddHylandAuthentication(authOptions)` | `IServiceCollection` | Cookie and OpenID Connect authentication only |
| `UseHylandAuthentication()` | `WebApplication` | Middleware and the `/account` endpoints |
| `GetOnBaseApp()` | `IHost` | Resolves the singleton `OnBaseApp` |
| `CreateOnBaseScope(out app)` | `IHost` | Creates a scope and resolves its `OnBaseScopedApp` |

The apps are registered as their concrete types, `OnBaseApp` and `OnBaseScopedApp`. Inject those types rather than
`IOnBaseApp`.

## Related Packages

- [HyRest](../HyRest/): the main HyRest library, with the Document Management, Workflow, WorkView and Administration APIs
- [HyRest.Abstractions](../HyRest.Abstractions/): the contracts and API models
- [HyRest.FileTypeMapping](../HyRest.FileTypeMapping/): maps file extensions and MIME types to Hyland file types

## License

See the LICENSE file in the root directory.
