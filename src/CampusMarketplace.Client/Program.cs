using CampusMarketplace.Client.Api;
using CampusMarketplace.Client.Services;
using CampusMarketplace.ServiceDefaults;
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
            builder.AddServiceDefaults();

            // No secrets live here: this is a public client (Authorization Code + PKCE). Per-environment
            // values come from appsettings.<Environment>.json or environment variables.
            var fallbackBaseUrl = builder.Configuration["Api:BaseUrl"];
            var catalogBaseUrl = RequiredOrFallback(builder.Configuration, "Api:CatalogBaseUrl", fallbackBaseUrl);
            var listingsBaseUrl = RequiredOrFallback(builder.Configuration, "Api:ListingsBaseUrl", fallbackBaseUrl);
            var messagingBaseUrl = RequiredOrFallback(builder.Configuration, "Api:MessagingBaseUrl", fallbackBaseUrl);
            var authority = Required(builder.Configuration, "Auth:Authority");
            var clientId = Required(builder.Configuration, "Auth:ClientId");
            var scopes = builder.Configuration.GetSection("Auth:Scopes").Get<string[]>() ?? [];

            builder.Services.AddRazorPages();
            builder.Services.AddHttpContextAccessor();
            builder.Services.AddScoped<IAccessTokenProvider, HttpContextAccessTokenProvider>();
            builder.Services.AddTransient<BearerTokenHandler>();
            builder.Services.AddTransient(_ => new ServiceRoutingHandler(
                new Uri(catalogBaseUrl.TrimEnd('/') + "/"),
                new Uri(listingsBaseUrl.TrimEnd('/') + "/"),
                new Uri(messagingBaseUrl.TrimEnd('/') + "/")));
            builder.Services.AddHttpClient<ApiClient>(client => client.BaseAddress = new Uri(listingsBaseUrl.TrimEnd('/') + "/"))
                .AddHttpMessageHandler<ServiceRoutingHandler>()
                .AddHttpMessageHandler<BearerTokenHandler>();
            builder.Services.AddScoped<InventoryClient>();
            builder.Services.AddSingleton(TimeProvider.System);

            builder.Services.AddScoped<IAccessTokenScopes, AccessTokenScopes>();
            builder.Services.AddScoped<IUsersApi, UsersApi>();
            builder.Services.AddScoped<ICategoriesApi, CategoriesApi>();
            builder.Services.AddScoped<IListingsApi, ListingsApi>();
            builder.Services.AddScoped<IConversationsApi, ConversationsApi>();
            builder.Services.AddTransient<FiltersApi>();
            builder.Services.AddTransient<SearchApi>();
            builder.Services.AddScoped<IMediaApi, MediaApi>();
            builder.Services.AddSingleton(MediaLimits.From(builder.Configuration));
            builder.Services.AddScoped<IAvailabilityApi, AvailabilityApi>();
            builder.Services.AddSingleton(new ApiLocation(listingsBaseUrl));

            builder.Services.AddAuthentication(options =>
                {
                    options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                    options.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
                })
                .AddCookie(options =>
                {
                    // The cookie holds the tokens (SaveTokens), so it must never be readable by script or sent over plain HTTP.
                    options.Cookie.Name = ".Campusly.Auth";
                    options.Cookie.HttpOnly = true;
                    options.Cookie.SameSite = SameSiteMode.Lax;
                    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
                    options.ExpireTimeSpan = TimeSpan.FromHours(8);
                    options.SlidingExpiration = false;
                })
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

                    // The photo script calls page handlers with XMLHttpRequest/fetch. If the sign-in cookie has expired it must get a
                    // 401 it can act on, not Keycloak's login page (which it cannot follow). Ordinary page requests are unchanged.
                    options.Events.OnRedirectToIdentityProvider = context =>
                    {
                        if (context.Request.Headers.XRequestedWith == "XMLHttpRequest")
                        {
                            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                            context.Response.ContentType = "application/json";
                            var signIn = "/signin?returnUrl=" + Uri.EscapeDataString(LocalUrl.Local(context.Request.Path));
                            context.HandleResponse();
                            return context.Response.WriteAsJsonAsync(new { error = "Please sign in again.", signInUrl = signIn });
                        }

                        return Task.CompletedTask;
                    };

                    // A cancelled or failed sign-in (for example the user pressing "back" at the login page) goes home, not to a 500.
                    options.Events.OnRemoteFailure = context =>
                    {
                        context.Response.Redirect("/?signin=failed");
                        context.HandleResponse();
                        return Task.CompletedTask;
                    };
                });
            builder.Services.AddAuthorization();

            var app = builder.Build();

            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler("/Error");
                app.UseHsts();
            }

            app.UseServiceDefaults();
            app.UseHttpsRedirection();
            app.UseStaticFiles();
            app.UseRouting();
            app.MapDefaultEndpoints();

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

            // Every sign-in finishes at /signed-in, which sends a student without a profile to Create Profile.
            app.MapGet("/signin", (string? returnUrl) => Results.Challenge(new AuthenticationProperties
            {
                RedirectUri = "/signed-in?returnUrl=" + Uri.EscapeDataString(LocalUrl.Local(returnUrl))
            }));
            app.MapGet("/signout", () => Results.SignOut(
                new AuthenticationProperties { RedirectUri = "/" },
                [CookieAuthenticationDefaults.AuthenticationScheme, OpenIdConnectDefaults.AuthenticationScheme]));
            app.MapGet("/health", () => Results.Ok(new { service = "client", status = "Healthy", timestamp = DateTime.UtcNow })).AllowAnonymous();
            app.MapRazorPages();

            app.Run();
        }

        private static string RequiredOrFallback(IConfiguration configuration, string key, string? fallback)
        {
            var value = configuration[key];
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }

            if (!string.IsNullOrWhiteSpace(fallback))
            {
                return fallback;
            }

            throw new InvalidOperationException($"Configuration value '{key}' is required. Set it in appsettings.<Environment>.json or as an environment variable.");
        }

        private static string Required(IConfiguration configuration, string key)
        {
            var value = configuration[key];
            return string.IsNullOrWhiteSpace(value)
                ? throw new InvalidOperationException($"Configuration value '{key}' is required. Set it in appsettings.<Environment>.json or as an environment variable.")
                : value;
        }
    }
}
