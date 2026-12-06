using CampusMarketplace.Contracts.Common;
using CampusMarketplace.Messaging.Api.Authorization;
using CampusMarketplace.Messaging.Api.Clients;
using CampusMarketplace.Messaging.Api.Services;
using CampusMarketplace.Messaging.Data.Context;
using CampusMarketplace.Messaging.Data.Repositories;
using CampusMarketplace.ServiceDefaults;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using System.Text.Json.Serialization;

namespace CampusMarketplace.Messaging.Api
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);
            builder.AddServiceDefaults();

            builder.Services.AddControllers()
                .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
            builder.Services.AddEndpointsApiExplorer();
            builder.Services.AddSwaggerGen(options =>
            {
                var swagger = builder.Configuration.GetSection("Swagger");
                var authorizationUrl = swagger["AuthorizationUrl"];
                var tokenUrl = swagger["TokenUrl"];

                if (string.IsNullOrWhiteSpace(authorizationUrl) || string.IsNullOrWhiteSpace(tokenUrl))
                {
                    return;
                }

                options.AddSecurityDefinition(SecurityRequirementOperationFilter.SchemeName, new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.OAuth2,
                    Flows = new OpenApiOAuthFlows
                    {
                        AuthorizationCode = new OpenApiOAuthFlow
                        {
                            AuthorizationUrl = new Uri(authorizationUrl),
                            TokenUrl = new Uri(tokenUrl),
                            Scopes = Scopes.All.ToDictionary(scope => scope, scope => scope)
                        }
                    }
                });

                options.OperationFilter<SecurityRequirementOperationFilter>();
            });

            var connectionString = builder.Configuration.GetConnectionString("messaging-db")
                ?? builder.Configuration.GetConnectionString("CampusMarketplaceDatabase");
            builder.Services.AddDbContext<MessagingDbContext>(options => options.UseSqlServer(connectionString));

            builder.Services.AddCampuslyAuthentication(builder.Configuration);
            builder.Services.AddHttpContextAccessor();
            builder.Services.AddScoped<ICurrentUser, CurrentUser>();
            builder.Services.AddTransient<ForwardBearerTokenHandler>();

            var catalogBaseUrl = builder.Configuration["Services:Catalog"] ?? "https+http://catalog";
            builder.Services.AddHttpClient<ICatalogClient, CatalogHttpClient>(client =>
                client.BaseAddress = new Uri(catalogBaseUrl.TrimEnd('/') + "/"))
                .AddHttpMessageHandler<ForwardBearerTokenHandler>();

            var listingsBaseUrl = builder.Configuration["Services:Listings"] ?? "https+http://listings";
            builder.Services.AddHttpClient<IListingsClient, ListingsHttpClient>(client =>
                client.BaseAddress = new Uri(listingsBaseUrl.TrimEnd('/') + "/"))
                .AddHttpMessageHandler<ForwardBearerTokenHandler>();

            builder.Services.AddScoped<IConversationRepository, ConversationRepository>();
            builder.Services.AddScoped<IMessageRepository, MessageRepository>();
            builder.Services.AddScoped<IConversationService, ConversationService>();

            var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
            builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
                policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod()));

            var app = builder.Build();

            if (app.Environment.IsDevelopment())
            {
                using (var scope = app.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<MessagingDbContext>();
                    if (db.Database.IsRelational())
                    {
                        db.Database.Migrate();
                    }
                }

                app.UseSwagger();
                app.UseSwaggerUI(options =>
                {
                    var clientId = builder.Configuration["Swagger:OAuthClientId"];
                    if (!string.IsNullOrWhiteSpace(clientId))
                    {
                        options.OAuthClientId(clientId);
                        options.OAuthUsePkce();
                    }
                });
            }

            app.UseServiceDefaults();
            app.UseHttpsRedirection();
            app.UseCors();
            app.UseAuthentication();
            app.UseAuthorization();

            app.MapControllers();
            app.MapDefaultEndpoints();

            app.MapGet("/health", async (MessagingDbContext db) =>
            {
                var databaseUp = await db.Database.CanConnectAsync();
                var body = new HealthResponseDto("messaging", databaseUp ? "Healthy" : "Unhealthy", databaseUp ? "Up" : "Down", DateTime.UtcNow);
                return databaseUp ? Results.Ok(body) : Results.Json(body, statusCode: 503);
            }).AllowAnonymous();

            app.Run();
        }
    }
}
