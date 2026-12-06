using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace CampusMarketplace.Messaging.Api.Authorization
{
    // Documents, per operation, which OAuth2 scope a caller needs and the 401/403 responses it can return.
    // The attributes are the source of truth, so the docs cannot drift from the real policies.
    public sealed class SecurityRequirementOperationFilter : IOperationFilter
    {
        public const string SchemeName = "oauth2";

        public void Apply(OpenApiOperation operation, OperationFilterContext context)
        {
            var method = context.MethodInfo;
            var controller = method.DeclaringType;

            if (method.GetCustomAttributes(typeof(AllowAnonymousAttribute), inherit: true).Length > 0
                || controller?.GetCustomAttributes(typeof(AllowAnonymousAttribute), inherit: true).Length > 0)
            {
                return;
            }

            var authorize = method.GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true).OfType<AuthorizeAttribute>().FirstOrDefault()
                ?? controller?.GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true).OfType<AuthorizeAttribute>().FirstOrDefault();

            if (authorize?.Policy is null)
            {
                return;
            }

            operation.Security ??= [];
            operation.Security.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(SchemeName, context.Document)] = new List<string> { authorize.Policy }
            });

            operation.Responses ??= [];
            operation.Responses.TryAdd("401", new OpenApiResponse { Description = "Missing or invalid bearer token." });
            operation.Responses.TryAdd("403", new OpenApiResponse { Description = $"Token lacks the '{authorize.Policy}' scope, or the caller may not act on this resource." });
        }
    }
}
