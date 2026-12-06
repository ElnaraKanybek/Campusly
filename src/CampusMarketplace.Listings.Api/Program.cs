using CampusMarketplace.Contracts.Common;
using CampusMarketplace.Listings.Api.Authorization;
using CampusMarketplace.Listings.Api.Clients;
using CampusMarketplace.Listings.Api.Services;
using CampusMarketplace.Listings.Data.Context;
using CampusMarketplace.Listings.Data.Repositories;
using CampusMarketplace.Listings.Data.Storage;
using CampusMarketplace.ServiceDefaults;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using System.Text.Json.Serialization;

namespace CampusMarketplace.Listings.Api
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

            var connectionString = builder.Configuration.GetConnectionString("listings-db")
                ?? builder.Configuration.GetConnectionString("CampusMarketplaceDatabase");
            builder.Services.AddDbContext<ListingsDbContext>(options => options.UseSqlServer(connectionString));

            builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();

            builder.Services.AddCampuslyAuthentication(builder.Configuration);
            builder.Services.AddHttpContextAccessor();
            builder.Services.AddScoped<ICurrentUser, CurrentUser>();
            builder.Services.AddTransient<ForwardBearerTokenHandler>();

            var catalogBaseUrl = builder.Configuration["Services:Catalog"] ?? "https+http://catalog";
            builder.Services.AddHttpClient<ICatalogClient, CatalogHttpClient>(client =>
                client.BaseAddress = new Uri(catalogBaseUrl.TrimEnd('/') + "/"))
                .AddHttpMessageHandler<ForwardBearerTokenHandler>();

            builder.Services.AddScoped<IInventoryRepository, InventoryRepository>();
            builder.Services.AddScoped<IInventoryService, InventoryService>();

            builder.Services.AddScoped<IListingRepository, ListingRepository>();
            builder.Services.AddScoped<IListingService, ListingService>();

            builder.Services.AddScoped<ISearchRepository, SearchRepository>();
            builder.Services.AddScoped<ISearchService, SearchService>();

            builder.Services.AddScoped<IMediaRepository, MediaRepository>();
            var mediaRoot = Path.Combine(builder.Environment.ContentRootPath, builder.Configuration["Media:StorageRoot"] ?? "App_Data/uploads");
            builder.Services.AddScoped<IFileStorage>(_ => new LocalFileStorage(mediaRoot));
            builder.Services.AddScoped<IMediaService, MediaService>();

            var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
            builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
                policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod()));

            var app = builder.Build();

            if (app.Environment.IsDevelopment())
            {
                using (var scope = app.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<ListingsDbContext>();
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

            app.MapGet("/health", async (ListingsDbContext db) =>
            {
                var databaseUp = await db.Database.CanConnectAsync();
                var body = new HealthResponseDto("listings", databaseUp ? "Healthy" : "Unhealthy", databaseUp ? "Up" : "Down", DateTime.UtcNow);
                return databaseUp ? Results.Ok(body) : Results.Json(body, statusCode: 503);
            }).AllowAnonymous();

            app.Run();
        }
    }
}
