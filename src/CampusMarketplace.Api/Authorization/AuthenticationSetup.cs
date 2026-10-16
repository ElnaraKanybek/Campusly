using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;

namespace CampusMarketplace.Api.Authorization
{
    public static class AuthenticationSetup
    {
        public static IServiceCollection AddCampuslyAuthentication(this IServiceCollection services, IConfiguration configuration)
        {
            var authority = configuration["Authentication:Authority"];
            var audience = configuration["Authentication:Audience"];
            if (string.IsNullOrWhiteSpace(authority) || string.IsNullOrWhiteSpace(audience))
            {
                throw new InvalidOperationException("Authentication:Authority and Authentication:Audience must be configured (appsettings.<Environment>.json, user-secrets, or environment variables).");
            }

            services
                .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer(options =>
                {
                    // Signing keys and the expected issuer come from the authority's OIDC discovery document.
                    options.Authority = authority;
                    options.Audience = audience;
                    options.RequireHttpsMetadata = configuration.GetValue("Authentication:RequireHttpsMetadata", true);

                    // Keep raw claim names ("sub", "scope") instead of the legacy WS-* URIs.
                    options.MapInboundClaims = false;

                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidateAudience = true,
                        ValidateLifetime = true,
                        ValidateIssuerSigningKey = true,
                        RequireSignedTokens = true,
                        RequireExpirationTime = true,
                        ClockSkew = TimeSpan.FromSeconds(30),
                        NameClaimType = "sub"
                    };

                    // Every caller identity is derived from "sub"; a token without one (e.g. client credentials) is not a user.
                    options.Events = new JwtBearerEvents
                    {
                        OnTokenValidated = context =>
                        {
                            if (string.IsNullOrWhiteSpace(context.Principal?.FindFirst("sub")?.Value))
                            {
                                context.Fail("The access token has no subject (sub) claim.");
                            }

                            return Task.CompletedTask;
                        }
                    };
                });

            return services;
        }

        public static IServiceCollection AddCampuslyAuthorization(this IServiceCollection services)
        {
            services.AddAuthorization(options =>
            {
                foreach (var scope in Scopes.All)
                {
                    options.AddPolicy(scope, policy => policy
                        .RequireAuthenticatedUser()
                        .RequireAssertion(context => HasScope(context, scope)));
                }

                // Endpoints without an explicit [Authorize] or [AllowAnonymous] still require a signed-in caller.
                options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
            });

            return services;
        }

        // Keycloak (and RFC 9068) put scopes in one space-delimited "scope" claim; some providers emit one claim per scope.
        private static bool HasScope(AuthorizationHandlerContext context, string requiredScope)
        {
            return context.User.FindAll("scope")
                .SelectMany(claim => claim.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                .Contains(requiredScope, StringComparer.Ordinal);
        }
    }
}
