using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace CampusMarketplace.IntegrationTests.Infrastructure
{
    // Stand-in caller until the API validates bearer tokens (#6): the X-Test-User header becomes the `sub`
    // claim that ICurrentUser reads. #6's PR deletes this filter and moves ApiTests to CreateClient(token).
    public sealed class TestCallerStartupFilter : IStartupFilter
    {
        public const string Header = "X-Test-User";

        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
        {
            return app =>
            {
                app.Use(async (context, nextMiddleware) =>
                {
                    if (context.Request.Headers.TryGetValue(Header, out var subject))
                    {
                        var claims = new[] { new Claim("sub", subject.ToString()), new Claim("email", $"{subject}@example.edu") };
                        context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"));
                    }

                    await nextMiddleware();
                });
                next(app);
            };
        }
    }
}
