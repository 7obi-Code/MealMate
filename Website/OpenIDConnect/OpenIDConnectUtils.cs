using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.HttpOverrides;
using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace LobbyLink.Website.OpenIDConnect;

public class OpenIDConnectUtils
{
    public void ConfigureBuild(WebApplicationBuilder builder)
    {
        builder.Services.AddAuthentication(options =>
        {
            options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
        })
        .AddCookie(options =>
        {
            options.Cookie.HttpOnly = true;
            options.Cookie.IsEssential = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        })
        .AddOpenIdConnect(OpenIdConnectDefaults.AuthenticationScheme, options =>
        {
            options.Authority = builder.Configuration["OpenIDRealmURI"];
            options.ClientId = builder.Configuration["OpenIDClient"];
            options.ClientSecret = builder.Configuration["OpenIDSecret"];
            options.CallbackPath = "/signin-oidc";
            options.ResponseType = "code";
            options.SaveTokens = true;
            options.GetClaimsFromUserInfoEndpoint = true;
            options.MapInboundClaims = false;
            options.Scope.Clear();
            options.Scope.Add("openid");
            options.Scope.Add("profile");
            options.Scope.Add("ucn");
            options.Scope.Add("email");
            options.TokenValidationParameters = new TokenValidationParameters
            {
                NameClaimType = "name",
                RoleClaimType = "roles"
            };
            options.Events = new OpenIdConnectEvents
            {
                OnRedirectToIdentityProvider = context =>
                {
                    Console.WriteLine(
                        $"OpenID Connect redirect URI: {context.ProtocolMessage.RedirectUri}");
                    return Task.CompletedTask;
                },
                OnAuthenticationFailed = context =>
                {
                    context.HandleResponse();
                    context.Response.Redirect(
                        "/Error?message=" +
                        Uri.EscapeDataString(context.Exception.Message));
                    return Task.CompletedTask;
                }
            };
        });

        var authorization = builder.Services.AddAuthorizationBuilder();
        if (!builder.Configuration.GetValue("DemoMode", true))
        {
            authorization.SetFallbackPolicy(
                new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
                    .RequireAuthenticatedUser()
                    .Build());
        }

        builder.Services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders =
                ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.KnownNetworks.Clear();
            options.KnownProxies.Clear();
        });

        builder.Services.Configure<SessionOptions>(options =>
        {
            options.Cookie.Name = ".MealMate.Session";
            options.Cookie.HttpOnly = true;
            options.Cookie.IsEssential = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        });
    }

    public void ConfigureApp(WebApplication app)
    {
        // Process Render's forwarded scheme before HTTPS redirects and auth redirects.
        app.UseForwardedHeaders();

        if (!app.Environment.IsDevelopment())
        {
            app.UseExceptionHandler("/Home/Error");
            app.UseHsts();
        }

        app.MapGet("/authentication/login", () =>
                TypedResults.Challenge(
                    new AuthenticationProperties { RedirectUri = "/" }))
            .AllowAnonymous();
        app.MapGet("/authentication/logout", () =>
                TypedResults.SignOut(
                    new AuthenticationProperties { RedirectUri = "/" }))
            .AllowAnonymous();

        app.UseHttpsRedirection();
        app.UseStaticFiles();
        app.UseRouting();
        app.UseSession();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllerRoute(
            name: "default",
            pattern: "{controller=Home}/{action=Index}/{id?}");
    }

    public JwtSecurityToken GetJwtPayload(HttpContext myContext)
    {
        var handler = new JwtSecurityTokenHandler();
        return handler.ReadJwtToken(myContext.GetTokenAsync("access_token").Result);
    }

    public string GetJwtClaim(HttpContext myContext, string theClaim)
    {
        JwtSecurityToken jwtPayload = GetJwtPayload(myContext);
        return jwtPayload.Claims.FirstOrDefault(claim => claim.Type == theClaim)!.Value;
    }
}

public static class MyConfiguration
{
    private static ConfigurationManager? _config;

    public static void Set(ConfigurationManager config) => _config = config;

    public static ConfigurationManager Get() =>
        _config ?? throw new InvalidOperationException("Configuration is not initialized.");
}
