using CampusMarketplace.Api.Authorization;
using CampusMarketplace.Api.Services;
using CampusMarketplace.Data.Context;
using CampusMarketplace.Data.Repositories;
using CampusMarketplace.Data.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using System.Text.Json.Serialization;

namespace CampusMarketplace.Api
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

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

            builder.Services.AddDbContext<CampusMarketplaceDbContext>(options =>
                options.UseSqlServer(builder.Configuration.GetConnectionString("CampusMarketplaceDatabase")));

            builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();

            builder.Services.AddCampuslyAuthentication(builder.Configuration);
            builder.Services.AddHttpContextAccessor();
            builder.Services.AddScoped<ICurrentUser, CurrentUser>();

            builder.Services.AddScoped<ICategoryRepository, CategoryRepository>();
            builder.Services.AddScoped<ICategoryService, CategoryService>();

            builder.Services.AddScoped<IUserRepository, UserRepository>();
            builder.Services.AddScoped<IUserService, UserService>();

            builder.Services.AddScoped<IInventoryRepository, InventoryRepository>();
            builder.Services.AddScoped<IInventoryService, InventoryService>();

            builder.Services.AddScoped<IListingRepository, ListingRepository>();
            builder.Services.AddScoped<IListingService, ListingService>();

            builder.Services.AddScoped<IFilterRepository, FilterRepository>();
            builder.Services.AddScoped<IFilterService, FilterService>();

            builder.Services.AddScoped<ISearchRepository, SearchRepository>();
            builder.Services.AddScoped<ISearchService, SearchService>();

            builder.Services.AddScoped<IMediaRepository, MediaRepository>();
            var mediaRoot = Path.Combine(builder.Environment.ContentRootPath, builder.Configuration["Media:StorageRoot"] ?? "App_Data/uploads");
            builder.Services.AddScoped<IFileStorage>(_ => new LocalFileStorage(mediaRoot));
            builder.Services.AddScoped<IMediaService, MediaService>();

            // Profile pictures are private, so they live in their own root, apart from the publicly served listing images.
            var pictureRoot = Path.Combine(builder.Environment.ContentRootPath, builder.Configuration["ProfilePicture:StorageRoot"] ?? "App_Data/profile-pictures");
            builder.Services.AddKeyedScoped<IFileStorage>(UserService.PictureStorageKey, (_, _) => new LocalFileStorage(pictureRoot));

            builder.Services.AddScoped<IConversationRepository, ConversationRepository>();
            builder.Services.AddScoped<IMessageRepository, MessageRepository>();
            builder.Services.AddScoped<IConversationService, ConversationService>();

            // Only the configured client origins may call the API from a browser; an empty list allows none.
            var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
            builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
                policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod()));

            var app = builder.Build();

            if (app.Environment.IsDevelopment())
            {
                using (var scope = app.Services.CreateScope())
                {
                    scope.ServiceProvider.GetRequiredService<CampusMarketplaceDbContext>().Database.Migrate();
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

            app.UseHttpsRedirection();

            app.UseCors();

            app.UseAuthentication();
            app.UseAuthorization();

            app.MapControllers();

            app.MapGet("/health", async (CampusMarketplaceDbContext db) =>
            {
                var databaseUp = await db.Database.CanConnectAsync();
                var body = new { service = "campus-marketplace", status = databaseUp ? "Healthy" : "Unhealthy", database = databaseUp ? "Up" : "Down", timestamp = DateTime.UtcNow };
                return databaseUp ? Results.Ok(body) : Results.Json(body, statusCode: 503);
            }).AllowAnonymous();

            app.Run();
        }
    }
}
