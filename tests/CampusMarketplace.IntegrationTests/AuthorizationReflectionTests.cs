using System.Reflection;
using CampusMarketplace.Api.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;

namespace CampusMarketplace.IntegrationTests
{
    // The fallback policy only requires a signed-in caller. Every action must state its intent explicitly,
    // so a new endpoint cannot silently ship without a scope check.
    public sealed class AuthorizationReflectionTests
    {
        private static readonly Assembly ApiAssembly = typeof(Scopes).Assembly;

        [Fact]
        public void EveryControllerAction_IsAllowAnonymousOrHasScopePolicy()
        {
            var offenders = Actions()
                .Where(action => !IsAnonymous(action) && PolicyOf(action) is null)
                .Select(Describe)
                .ToList();

            Assert.Empty(offenders);
        }

        [Fact]
        public void EveryAuthorizeAttribute_NamesARegisteredScope()
        {
            var unknown = Actions()
                .Select(action => (action, policy: PolicyOf(action)))
                .Where(item => item.policy is not null && !Scopes.All.Contains(item.policy))
                .Select(item => $"{Describe(item.action)} -> {item.policy}")
                .ToList();

            Assert.Empty(unknown);
        }

        [Fact]
        public void Actions_AreDiscovered()
        {
            Assert.NotEmpty(Actions());
        }

        private static IEnumerable<MethodInfo> Actions()
        {
            return ApiAssembly.GetTypes()
                .Where(type => type is { IsAbstract: false } && typeof(ControllerBase).IsAssignableFrom(type))
                .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                .Where(method => method.GetCustomAttributes<HttpMethodAttribute>(inherit: true).Any());
        }

        private static bool IsAnonymous(MethodInfo action)
        {
            return action.GetCustomAttributes<AllowAnonymousAttribute>(inherit: true).Any()
                || action.DeclaringType!.GetCustomAttributes<AllowAnonymousAttribute>(inherit: true).Any();
        }

        private static string? PolicyOf(MethodInfo action)
        {
            var attribute = action.GetCustomAttributes<AuthorizeAttribute>(inherit: true).FirstOrDefault()
                ?? action.DeclaringType!.GetCustomAttributes<AuthorizeAttribute>(inherit: true).FirstOrDefault();

            return string.IsNullOrWhiteSpace(attribute?.Policy) ? null : attribute.Policy;
        }

        private static string Describe(MethodInfo action) => $"{action.DeclaringType!.Name}.{action.Name}";
    }
}
