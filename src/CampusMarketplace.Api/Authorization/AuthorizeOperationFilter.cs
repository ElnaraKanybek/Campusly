using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace CampusMarketplace.Api.Authorization
{
    // Publishes each action's policy in the OpenAPI document so Swagger shows which scope it needs.
    public sealed class AuthorizeOperationFilter(string schemeId) : IOperationFilter
    {
        public void Apply(OpenApiOperation operation, OperationFilterContext context)
        {
            var metadata = context.ApiDescription.ActionDescriptor.EndpointMetadata;
            if (metadata.OfType<IAllowAnonymous>().Any())
            {
                return;
            }

            var scopes = metadata.OfType<IAuthorizeData>()
                .Select(data => data.Policy)
                .OfType<string>()
                .Distinct()
                .ToList();

            operation.Security ??= [];
            operation.Security.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(schemeId, context.Document)] = scopes
            });

            operation.Responses ??= [];
            operation.Responses.TryAdd("401", new OpenApiResponse { Description = "Missing, expired, or otherwise invalid access token." });
            operation.Responses.TryAdd("403", new OpenApiResponse { Description = $"Token lacks the required scope ({string.Join(", ", scopes)}), or the caller does not own the resource." });
        }
    }
}
