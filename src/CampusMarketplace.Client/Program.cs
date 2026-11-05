using CampusMarketplace.Client.Api;
using CampusMarketplace.Client.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;

namespace CampusMarketplace.Client
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // No secrets live here: this is a public client (Authorization Code + PKCE). Per-environment
            // values come from appsettings.<Environment>.json or environment variables.
            var apiBaseUrl = Required(builder.Configuration, "Api:BaseUrl");
            var authority = Required(builder.Configuration, "Auth:Authority");
            var clientId = Required(builder.Configuration, "Auth:ClientId");
            var scopes = builder.Configuration.GetSection("Auth:Scopes").Get<string[]>() ?? [];

            builder.Services.AddRazorPages();
            builder.Services.AddHttpContextAccessor();
            builder.Services.AddScoped<IAccessTokenProvider, HttpContextAccessTokenProvider>();
            builder.Services.AddTransient<BearerTokenHandler>();
            builder.Services.AddHttpClient<ApiClient>(client => client.BaseAddress = new Uri(apiBaseUrl.TrimEnd('/') + "/"))
                .AddHttpMessageHandler<BearerTokenHandler>();

            builder.Services.AddScoped<IAccessTokenScopes, AccessTokenScopes>();
            builder.Services.AddScoped<IUsersApi, UsersApi>();
            builder.Services.AddScoped<ICategoriesApi, CategoriesApi>();
            builder.Services.AddScoped<IListingsApi, ListingsApi>();

            builder.Services.AddAuthentication(options =>
                {
                    options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                    options.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
                })
                .AddCookie()
                .AddOpenIdConnect(options =>
                {
                    options.Authority = authority;
                    options.ClientId = clientId;
                    options.ResponseType = "code";
                    options.UsePkce = true;
                    options.SaveTokens = true;
                    options.MapInboundClaims = false;
                    options.GetClaimsFromUserInfoEndpoint = true;
                    options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
                    options.Scope.Clear();
                    options.Scope.Add("openid");
                    options.Scope.Add("profile");
                    options.Scope.Add("email");
                    foreach (var scope in scopes)
                    {
                        options.Scope.Add(scope);
                    }
                });
            builder.Services.AddAuthorization();

            var app = builder.Build();

            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler("/Error");
                app.UseHsts();
            }

            app.UseHttpsRedirection();
            app.UseStaticFiles();
            app.UseRouting();

            // A 401 from the API means the token is missing, expired or rejected: send the user back to sign-in.
            app.Use(async (context, next) =>
            {
                try
                {
                    await next();
                }
                catch (ApiUnauthorizedException) when (!context.Response.HasStarted)
                {
                    await context.ChallengeAsync(new AuthenticationProperties { RedirectUri = context.Request.Path + context.Request.QueryString });
                }
            });

            app.UseAuthentication();
            app.UseAuthorization();

            app.MapGet("/signin", (string? returnUrl) => Results.Challenge(new AuthenticationProperties { RedirectUri = LocalOrRoot(returnUrl) }));
            app.MapGet("/signout", () => Results.SignOut(
                new AuthenticationProperties { RedirectUri = "/" },
                [CookieAuthenticationDefaults.AuthenticationScheme, OpenIdConnectDefaults.AuthenticationScheme]));
            app.MapRazorPages();

            app.Run();
        }

        private static string Required(IConfiguration configuration, string key)
        {
            var value = configuration[key];
            return string.IsNullOrWhiteSpace(value)
                ? throw new InvalidOperationException($"Configuration value '{key}' is required. Set it in appsettings.<Environment>.json or as an environment variable.")
                : value;
        }

        // Only same-site paths are honoured so a crafted returnUrl cannot bounce the user to another site.
        private static string LocalOrRoot(string? returnUrl)
        {
            return !string.IsNullOrEmpty(returnUrl) && returnUrl.StartsWith('/') && !returnUrl.StartsWith("//") && !returnUrl.StartsWith("/\\")
                ? returnUrl
                : "/";
        }
    }
}
