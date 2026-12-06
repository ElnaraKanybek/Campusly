using CampusMarketplace.Messaging.Api.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace CampusMarketplace.Messaging.UnitTests.Authorization
{
    public class AuthenticationSetupTests
    {
        private static readonly Dictionary<string, string?> Valid = new()
        {
            ["Authentication:Authority"] = "https://auth.example/realms/campusly",
            ["Authentication:Audience"] = "campusly-api"
        };

        [Fact]
        public void Configured_ValidatesIssuerAudienceLifetimeAndSignature()
        {
            var parameters = Parameters(Valid);

            Assert.True(parameters.ValidateIssuer);
            Assert.True(parameters.ValidateAudience);
            Assert.True(parameters.ValidateLifetime);
            Assert.True(parameters.ValidateIssuerSigningKey);
            Assert.True(parameters.RequireSignedTokens);
            Assert.True(parameters.RequireExpirationTime);
        }

        [Fact]
        public void Configured_PinsRs256AndKeepsClockSkewShort()
        {
            var parameters = Parameters(Valid);

            Assert.Equal([SecurityAlgorithms.RsaSha256], parameters.ValidAlgorithms);
            Assert.Equal(TimeSpan.FromSeconds(30), parameters.ClockSkew);
        }

        [Theory]
        [InlineData("Authentication:Authority")]
        [InlineData("Authentication:Audience")]
        public void MissingAuthorityOrAudience_RefusesToStart(string missing)
        {
            var settings = new Dictionary<string, string?>(Valid) { [missing] = "" };

            Assert.Throws<InvalidOperationException>(() => Parameters(settings));
        }

        private static TokenValidationParameters Parameters(Dictionary<string, string?> settings)
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
            var services = new ServiceCollection().AddLogging();
            services.AddCampuslyAuthentication(configuration);
            using var provider = services.BuildServiceProvider();
            return provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get(JwtBearerDefaults.AuthenticationScheme).TokenValidationParameters;
        }
    }
}
