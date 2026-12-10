using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace ExpenseTracker.Api.Auth;

/// <summary>
/// Sign-in with Microsoft Entra ID (OpenID Connect) and a 30-day session cookie, handled by the app itself.
///
/// The cookie is persistent (it has an expiry date) on purpose: iOS deletes session cookies whenever it closes
/// a Home Screen web app, so App Service Authentication (whose cookie is session-only) asked to sign in again
/// almost every time the app was opened.
///
/// Who may sign in is controlled in Entra ID: single-tenant app registration + user assignment required
/// (infra/setup-auth.sh, infra/add-user.sh).
/// </summary>
public static class SignIn
{
    /// <summary>Redirect URI already registered in the app registration (it was App Service Authentication's).</summary>
    public const string CallbackPath = "/.auth/login/aad/callback";

    public static readonly TimeSpan SessionLength = TimeSpan.FromDays(30);

    // Picks how to ask for sign-in: API calls get a 401, page loads go to the Microsoft login
    private const string ChallengeScheme = "SignIn";

    /// <summary>Sets up sign-in when Auth:ClientId is configured (in Azure). Returns whether it is enabled.</summary>
    public static bool AddSignIn(this WebApplicationBuilder builder)
    {
        var config = builder.Configuration;
        var clientId = config["Auth:ClientId"];
        if (string.IsNullOrEmpty(clientId)) return false;

        builder.Services
            .AddAuthentication(o =>
            {
                o.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                o.DefaultChallengeScheme = ChallengeScheme;
            })
            .AddPolicyScheme(ChallengeScheme, null, o => o.ForwardDefaultSelector = ctx =>
                ctx.Request.Path.StartsWithSegments("/api")
                    ? CookieAuthenticationDefaults.AuthenticationScheme
                    : OpenIdConnectDefaults.AuthenticationScheme)
            .AddCookie(o =>
            {
                o.Cookie.Name = "expenses.session";
                o.ExpireTimeSpan = SessionLength;
                o.SlidingExpiration = true; // using the app keeps renewing it
                // fetch can't follow a redirect to the Microsoft login: on 401 the React app reloads the page
                o.Events.OnRedirectToLogin = ctx => SetStatus(ctx.Response, StatusCodes.Status401Unauthorized);
                o.Events.OnRedirectToAccessDenied = ctx => SetStatus(ctx.Response, StatusCodes.Status403Forbidden);
            })
            .AddOpenIdConnect(o =>
            {
                o.Authority = $"https://login.microsoftonline.com/{config["Auth:TenantId"]}/v2.0";
                o.ClientId = clientId;
                o.ClientSecret = config["Auth:ClientSecret"];
                o.ResponseType = OpenIdConnectResponseType.Code;
                o.CallbackPath = CallbackPath;
                o.MapInboundClaims = false;
                o.Events.OnTicketReceived = ctx =>
                {
                    ctx.Properties!.IsPersistent = true; // cookie with an expiry date: survives iOS closing the app
                    return Task.CompletedTask;
                };
                // Cancelled or expired login: a page with a retry link (redirecting to "/" could loop)
                o.Events.OnRemoteFailure = async ctx =>
                {
                    ctx.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
                        .CreateLogger("SignIn").LogWarning(ctx.Failure, "Sign-in failed");
                    ctx.HandleResponse();
                    ctx.Response.StatusCode = StatusCodes.Status400BadRequest;
                    ctx.Response.ContentType = "text/html; charset=utf-8";
                    await ctx.Response.WriteAsync(FailurePage);
                };
            });

        // Every endpoint requires a signed-in user unless it is marked AllowAnonymous
        builder.Services.AddAuthorization(o => o.FallbackPolicy = o.DefaultPolicy);
        return true;
    }

    /// <summary>GET /logout: ends the session and shows the Microsoft account picker (same or another account).</summary>
    public static void MapSignOut(this IEndpointRouteBuilder app, bool authEnabled)
    {
        app.MapGet("/logout", async (HttpContext ctx) =>
        {
            if (!authEnabled)
            {
                // App Service Authentication's sign-out (when it is the one protecting the app)
                ctx.Response.Redirect("/.auth/logout?post_logout_redirect_uri=/");
                return;
            }

            await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            var properties = new AuthenticationProperties { RedirectUri = "/" };
            properties.SetParameter(OpenIdConnectParameterNames.Prompt, "select_account");
            await ctx.ChallengeAsync(OpenIdConnectDefaults.AuthenticationScheme, properties);
        }).AllowAnonymous();
    }

    private static Task SetStatus(HttpResponse response, int status)
    {
        response.StatusCode = status;
        return Task.CompletedTask;
    }

    private const string FailurePage = """
        <!doctype html>
        <html lang="en">
        <head>
          <meta charset="utf-8">
          <meta name="viewport" content="width=device-width, initial-scale=1">
          <title>Expense Tracker</title>
          <style>
            body { margin: 0; min-height: 100vh; display: grid; place-items: center; text-align: center;
                   font: 17px -apple-system, system-ui, sans-serif; background: #f2f2f7; color: #000; }
            a { display: inline-block; margin-top: 12px; padding: 12px 28px; border-radius: 14px;
                background: #007aff; color: #fff; text-decoration: none; }
            @media (prefers-color-scheme: dark) { body { background: #000; color: #fff; } }
          </style>
        </head>
        <body>
          <div>
            <p>Couldn't sign in.</p>
            <a href="/">Try again</a>
          </div>
        </body>
        </html>
        """;
}
