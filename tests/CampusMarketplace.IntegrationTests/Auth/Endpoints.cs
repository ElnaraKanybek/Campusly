using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ActionConstraints;
using Microsoft.Extensions.DependencyInjection;
using CampusMarketplace.IntegrationTests.Infrastructure;

namespace CampusMarketplace.IntegrationTests.Auth
{
    public sealed record Endpoint(HttpMethod Method, string Path, string? Policy, bool IsAnonymous, bool IsMultipart)
    {
        public override string ToString() => $"{Method} /{Path}" + (Policy is null ? " (public)" : $" [{Policy}]");

        public HttpRequestMessage Request()
        {
            var request = new HttpRequestMessage(Method, "/" + Path);
            if (IsMultipart)
            {
                // The upload action only accepts multipart, so a JSON body would be rejected with 415 before authorization runs.
                var form = new MultipartFormDataContent();
                form.Add(new ByteArrayContent([1, 2, 3]) { Headers = { ContentType = new("image/png") } }, "file", "photo.png");
                request.Content = form;
            }
            else if (Method != HttpMethod.Get && Method != HttpMethod.Delete)
            {
                request.Content = JsonContent.Create(new { });
            }

            return request;
        }
    }

    // Reads the endpoints from the running app instead of keeping a hand-written list, so a new
    // action is covered by the auth matrix the moment it exists.
    public static class Endpoints
    {
        public static IReadOnlyList<Endpoint> All(CampusApiFactory factory)
        {
            var provider = factory.Services.GetRequiredService<IActionDescriptorCollectionProvider>();

            return provider.ActionDescriptors.Items
                .OfType<ControllerActionDescriptor>()
                .Select(action => ToEndpoint(action))
                .OrderBy(endpoint => endpoint.Path)
                .ThenBy(endpoint => endpoint.Method.Method)
                .ToList();
        }

        public static IReadOnlyList<Endpoint> Protected(CampusApiFactory factory)
        {
            return All(factory).Where(endpoint => endpoint.Policy is not null).ToList();
        }

        public static IReadOnlyList<Endpoint> Public(CampusApiFactory factory)
        {
            return All(factory).Where(endpoint => endpoint.IsAnonymous).ToList();
        }

        private static Endpoint ToEndpoint(ControllerActionDescriptor action)
        {
            var method = action.ActionConstraints!.OfType<HttpMethodActionConstraint>().SelectMany(c => c.HttpMethods).First();
            var policy = action.EndpointMetadata.OfType<AuthorizeAttribute>().Select(a => a.Policy).FirstOrDefault(p => p is not null);
            var anonymous = action.EndpointMetadata.OfType<IAllowAnonymous>().Any();
            var multipart = action.Parameters.Any(p => p.ParameterType == typeof(IFormFile) || p.BindingInfo?.BindingSource == BindingSource.Form);
            // Ids that cannot exist: a request with the right scope must never change or delete seeded rows.
            var path = Regex.Replace(action.AttributeRouteInfo!.Template!, @"\{\*?(\w+)[^}]*\}", match =>
            {
                var parameter = action.Parameters.FirstOrDefault(p => p.Name == match.Groups[1].Value);
                return parameter?.ParameterType == typeof(Guid) ? Guid.NewGuid().ToString() : "999999";
            });

            return new Endpoint(new HttpMethod(method), path, policy, anonymous, multipart);
        }
    }
}
