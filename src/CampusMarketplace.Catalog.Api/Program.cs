using CampusMarketplace.Catalog.Api.Authorization;
using CampusMarketplace.Catalog.Api.Services;
using CampusMarketplace.Catalog.Data.Context;
using CampusMarketplace.Catalog.Data.Repositories;
using CampusMarketplace.Catalog.Data.Storage;
using CampusMarketplace.Contracts.Common;
using CampusMarketplace.ServiceDefaults;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using System.Text.Json.Serialization;

namespace CampusMarketplace.Catalog.Api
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

            var connectionString = builder.Configuration.GetConnectionString("catalog-db")
                ?? builder.Configuration.GetConnectionString("CampusMarketplaceDatabase");
            builder.Services.AddDbContext<CatalogDbContext>(options => options.UseSqlServer(connectionString));

            builder.Services.AddCampuslyAuthentication(builder.Configuration);
            builder.Services.AddHttpContextAccessor();
            builder.Services.AddScoped<ICurrentUser, CurrentUser>();

            builder.Services.AddScoped<ICategoryRepository, CategoryRepository>();
            builder.Services.AddScoped<ICategoryService, CategoryService>();

            builder.Services.AddScoped<IUserRepository, UserRepository>();
            builder.Services.AddScoped<IUserService, UserService>();

            builder.Services.AddScoped<IFilterRepository, FilterRepository>();
            builder.Services.AddScoped<IFilterService, FilterService>();

            var pictureRoot = Path.Combine(builder.Environment.ContentRootPath, builder.Configuration["ProfilePicture:StorageRoot"] ?? "App_Data/profile-pictures");
            builder.Services.AddKeyedScoped<IFileStorage>(UserService.PictureStorageKey, (_, _) => new LocalFileStorage(pictureRoot));

            var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
            builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
                policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod()));

            var app = builder.Build();

            if (app.Environment.IsDevelopment())
            {
                using (var scope = app.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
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

            app.MapGet("/health", async (CatalogDbContext db) =>
            {
                var databaseUp = await db.Database.CanConnectAsync();
                var body = new HealthResponseDto("catalog", databaseUp ? "Healthy" : "Unhealthy", databaseUp ? "Up" : "Down", DateTime.UtcNow);
                return databaseUp ? Results.Ok(body) : Results.Json(body, statusCode: 503);
            }).AllowAnonymous();

            app.Run();
        }
    }
}
