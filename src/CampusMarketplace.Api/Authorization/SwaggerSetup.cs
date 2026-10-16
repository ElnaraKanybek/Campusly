using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerUI;

namespace CampusMarketplace.Api.Authorization
{
    // Swagger UI acts as an interactive public OAuth client: authorization code + PKCE, no client secret.
    // Without Swagger:OAuthClientId it falls back to a paste-a-bearer-token button.
    public static class SwaggerSetup
    {
        private const string OAuthSchemeId = "oauth2";
        private const string BearerSchemeId = "bearer";

        public static IServiceCollection AddCampuslySwagger(this IServiceCollection services, IConfiguration configuration)
        {
            var useOAuth = !string.IsNullOrWhiteSpace(configuration["Swagger:OAuthClientId"]);

            services.AddSwaggerGen(options =>
            {
                if (useOAuth)
                {
                    options.AddSecurityDefinition(OAuthSchemeId, new OpenApiSecurityScheme
                    {
                        Type = SecuritySchemeType.OAuth2,
                        Description = "Sign in through the identity provider (authorization code + PKCE).",
                        Flows = new OpenApiOAuthFlows
                        {
                            AuthorizationCode = new OpenApiOAuthFlow
                            {
                                AuthorizationUrl = new Uri(configuration["Swagger:AuthorizationUrl"]!),
                                TokenUrl = new Uri(configuration["Swagger:TokenUrl"]!),
                                Scopes = Scopes.All.ToDictionary(scope => scope, scope => scope)
                            }
                        }
                    });
                }
                else
                {
                    options.AddSecurityDefinition(BearerSchemeId, new OpenApiSecurityScheme
                    {
                        Type = SecuritySchemeType.Http,
                        Scheme = "bearer",
                        BearerFormat = "JWT",
                        Description = "Paste an access token issued by the identity provider."
                    });
                }

                options.OperationFilter<AuthorizeOperationFilter>(useOAuth ? OAuthSchemeId : BearerSchemeId);
            });

            return services;
        }

        public static void ConfigureCampuslyOAuth(this SwaggerUIOptions options, IConfiguration configuration)
        {
            var clientId = configuration["Swagger:OAuthClientId"];
            if (string.IsNullOrWhiteSpace(clientId))
            {
                return;
            }

            options.OAuthClientId(clientId);
            options.OAuthUsePkce();
            options.OAuthScopes(["openid", .. Scopes.All]);
        }
    }
}
