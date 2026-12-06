using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;

namespace CampusMarketplace.Messaging.Api.Authorization
{
    // The API is a resource server only: Keycloak issues the tokens, this validates them.
    public static class AuthenticationSetup
    {
        public static IServiceCollection AddCampuslyAuthentication(this IServiceCollection services, IConfiguration configuration)
        {
            var section = configuration.GetSection("Authentication");
            var authority = section["Authority"];
            var audience = section["Audience"];
            if (string.IsNullOrWhiteSpace(authority) || string.IsNullOrWhiteSpace(audience))
            {
                throw new InvalidOperationException("Authentication:Authority and Authentication:Audience must be configured.");
            }

            services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer(options =>
                {
                    options.Authority = authority;
                    options.Audience = audience;
                    options.RequireHttpsMetadata = section.GetValue("RequireHttpsMetadata", true);
                    // Keep raw JWT claim names (`sub`, `scope`, `email`) instead of the WS-Fed URIs.
                    options.MapInboundClaims = false;

                    options.TokenValidationParameters.ValidateIssuer = true;
                    options.TokenValidationParameters.ValidateAudience = true;
                    options.TokenValidationParameters.ValidateLifetime = true;
                    options.TokenValidationParameters.ValidateIssuerSigningKey = true;
                    options.TokenValidationParameters.RequireExpirationTime = true;
                    options.TokenValidationParameters.RequireSignedTokens = true;
                    options.TokenValidationParameters.NameClaimType = "sub";
                    // Keycloak signs with RS256; pinning it rejects a token that picks a weaker or different algorithm.
                    options.TokenValidationParameters.ValidAlgorithms = [SecurityAlgorithms.RsaSha256];
                    // A token is dead 30 s after `exp`, not the library default of 5 minutes.
                    options.TokenValidationParameters.ClockSkew = TimeSpan.FromSeconds(30);

                    options.Events = new JwtBearerEvents
                    {
                        OnTokenValidated = context =>
                        {
                            if (string.IsNullOrWhiteSpace(context.Principal?.FindFirst("sub")?.Value))
                            {
                                context.Fail("The access token has no `sub` claim.");
                            }

                            return Task.CompletedTask;
                        }
                    };
                });

            services.AddAuthorizationBuilder()
                .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
                .AddScopePolicies();

            return services;
        }

        private static AuthorizationBuilder AddScopePolicies(this AuthorizationBuilder builder)
        {
            foreach (var scope in Scopes.All)
            {
                builder.AddPolicy(scope, policy => policy
                    .RequireAuthenticatedUser()
                    .RequireAssertion(context => Scopes.HasScope(context.User, scope)));
            }

            return builder;
        }
    }
}
