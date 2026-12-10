using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using ExpenseTracker.Api.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace ExpenseTracker.Tests;

/// <summary>The app with Microsoft sign-in configured, as in Azure. Nothing here calls Microsoft.</summary>
public class SignInTestApp : TestApp
{
    /// <summary>Requests with this header count as signed in (stands in for the session cookie).</summary>
    public const string UserHeader = "X-Test-User";

    public const string AuthorizeEndpoint = "https://login.microsoftonline.com/test/oauth2/v2.0/authorize";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Auth:ClientId", "11111111-1111-1111-1111-111111111111");
        builder.UseSetting("Auth:TenantId", "22222222-2222-2222-2222-222222222222");
        builder.UseSetting("Auth:ClientSecret", "test-secret");
        builder.ConfigureTestServices(services =>
        {
            // Microsoft's endpoints without downloading its metadata
            services.PostConfigure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, o =>
            {
                o.Configuration = new OpenIdConnectConfiguration { AuthorizationEndpoint = AuthorizeEndpoint };
                o.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(o.Configuration);
            });
            services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, TestUserHandler>("TestUser", null);
            services.Configure<AuthenticationOptions>(o => o.DefaultAuthenticateScheme = "TestUser");
        });
    }

    public HttpClient Client(string? user = null)
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        if (user != null) client.DefaultRequestHeaders.Add(UserHeader, user);
        return client;
    }
}

public class TestUserHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(SignInTestApp.UserHeader, out var user))
            return Task.FromResult(AuthenticateResult.NoResult());

        var identity = new ClaimsIdentity([new Claim("name", user.ToString())], Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
    }
}

public class SignInTests
{
    [Fact]
    public async Task Api_without_session_gets_401_instead_of_a_redirect()
    {
        using var app = new SignInTestApp();

        var response = await app.Client().GetAsync("/api/dashboard");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task Opening_the_app_without_session_goes_to_the_microsoft_login()
    {
        using var app = new SignInTestApp();

        var response = await app.Client().GetAsync("/");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location!;
        Assert.StartsWith(SignInTestApp.AuthorizeEndpoint, location.ToString());
        // The redirect URI already registered in the app registration
        Assert.Equal("http://localhost/.auth/login/aad/callback", QueryHelpers.ParseQuery(location.Query)["redirect_uri"]);
    }

    [Fact]
    public async Task Signed_in_user_can_use_the_api()
    {
        using var app = new SignInTestApp();

        var response = await app.Client(user: "pol").GetAsync("/api/dashboard");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Health_and_wallet_do_not_need_a_session()
    {
        using var app = new SignInTestApp();

        Assert.Equal(HttpStatusCode.OK, (await app.Client().GetAsync("/api/health")).StatusCode);

        var payment = await app.WalletClient().PostAsJsonAsync("/api/wallet",
            new { merchant = "Hill Station Cafe", amount = "A$4.50" });
        Assert.Equal(HttpStatusCode.OK, payment.StatusCode);

        // Without its token the wallet route still answers with its own message for the shortcut
        var noToken = await app.Client().PostAsJsonAsync("/api/wallet", new { merchant = "X", amount = "1" });
        Assert.Equal(HttpStatusCode.Unauthorized, noToken.StatusCode);
        Assert.Equal("Token incorrecto", (await TestApp.ReadJson(noToken)).GetProperty("message").GetString());
    }

    [Fact]
    public async Task Session_lasts_30_days_and_survives_ios_closing_the_app()
    {
        using var app = new SignInTestApp();

        var cookie = app.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(CookieAuthenticationDefaults.AuthenticationScheme);
        Assert.Equal(TimeSpan.FromDays(30), cookie.ExpireTimeSpan);
        Assert.True(cookie.SlidingExpiration);

        // After the Microsoft login the session cookie gets an expiry date (iOS drops session-only cookies)
        var oidc = app.Services.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>()
            .Get(OpenIdConnectDefaults.AuthenticationScheme);
        var scheme = new AuthenticationScheme(OpenIdConnectDefaults.AuthenticationScheme, null, typeof(OpenIdConnectHandler));
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(), new AuthenticationProperties(), scheme.Name);
        var received = new TicketReceivedContext(new DefaultHttpContext(), scheme, oidc, ticket);
        await oidc.Events.TicketReceived(received);
        Assert.True(received.Properties!.IsPersistent);
    }

    [Fact]
    public async Task Failed_login_shows_a_retry_page()
    {
        using var app = new SignInTestApp();

        var response = await app.Client().PostAsync(SignIn.CallbackPath,
            new FormUrlEncodedContent(new Dictionary<string, string> { ["error"] = "access_denied" }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Try again", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Sign_out_ends_the_session_and_shows_the_account_picker()
    {
        using var app = new SignInTestApp();

        var response = await app.Client(user: "pol").GetAsync("/logout");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith("expenses.session=;"));
        Assert.StartsWith(SignInTestApp.AuthorizeEndpoint, response.Headers.Location!.ToString());
        Assert.Equal("select_account", QueryHelpers.ParseQuery(response.Headers.Location!.Query)["prompt"]);
    }

    [Fact]
    public async Task Without_sign_in_configured_logout_uses_app_service_authentication()
    {
        using var app = new TestApp();

        var response = await app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false })
            .GetAsync("/logout");

        Assert.Equal("/.auth/logout?post_logout_redirect_uri=/", response.Headers.Location!.OriginalString);
    }
}
