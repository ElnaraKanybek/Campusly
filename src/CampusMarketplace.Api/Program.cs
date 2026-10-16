using CampusMarketplace.Api.Services;
using CampusMarketplace.Data.Context;
using CampusMarketplace.Data.Repositories;
using CampusMarketplace.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Text.Json.Serialization;

namespace CampusMarketplace.Api
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // The signing key lives only in appsettings.Development.json; other environments must supply it.
            if (string.IsNullOrWhiteSpace(builder.Configuration["Jwt:SigningKey"]))
            {
                throw new InvalidOperationException("Jwt:SigningKey is not configured. Use user-secrets or an environment variable outside Development.");
            }

            builder.Services.AddControllers()
                .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
            builder.Services.AddEndpointsApiExplorer();
            builder.Services.AddSwaggerGen();

            builder.Services.AddDbContext<CampusMarketplaceDbContext>(options =>
                options.UseSqlServer(builder.Configuration.GetConnectionString("CampusMarketplaceDatabase")));

            builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();

            builder.Services.AddScoped<ICategoryRepository, CategoryRepository>();
            builder.Services.AddScoped<ICategoryService, CategoryService>();

            builder.Services.AddScoped<IUserRepository, UserRepository>();
            builder.Services.AddScoped<IUserService, UserService>();

            builder.Services.AddScoped<ICredentialRepository, CredentialRepository>();
            builder.Services.AddScoped<IRefreshSessionRepository, RefreshSessionRepository>();
            builder.Services.AddScoped<IPasswordResetRepository, PasswordResetRepository>();
            builder.Services.AddScoped<IPasswordHasher<UserCredential>, PasswordHasher<UserCredential>>();
            builder.Services.AddScoped<ITokenGenerator, TokenGenerator>();
            builder.Services.AddScoped<IAuthService, AuthService>();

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

            builder.Services.AddScoped<IConversationRepository, ConversationRepository>();
            builder.Services.AddScoped<IMessageRepository, MessageRepository>();
            builder.Services.AddScoped<IConversationService, ConversationService>();

            var app = builder.Build();

            if (app.Environment.IsDevelopment())
            {
                using (var scope = app.Services.CreateScope())
                {
                    scope.ServiceProvider.GetRequiredService<CampusMarketplaceDbContext>().Database.Migrate();
                }

                app.UseSwagger();
                app.UseSwaggerUI();
            }

            app.UseHttpsRedirection();

            app.UseAuthorization();

            app.MapControllers();

            app.MapGet("/health", async (CampusMarketplaceDbContext db) =>
            {
                var databaseUp = await db.Database.CanConnectAsync();
                var body = new { service = "campus-marketplace", status = databaseUp ? "Healthy" : "Unhealthy", database = databaseUp ? "Up" : "Down", timestamp = DateTime.UtcNow };
                return databaseUp ? Results.Ok(body) : Results.Json(body, statusCode: 503);
            });

            app.Run();
        }
    }
}
