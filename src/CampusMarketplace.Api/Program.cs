using CampusMarketplace.Api.Authorization;
using CampusMarketplace.Api.Services;
using CampusMarketplace.Data.Context;
using CampusMarketplace.Data.Repositories;
using Microsoft.EntityFrameworkCore;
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
            builder.Services.AddCampuslySwagger(builder.Configuration);

            builder.Services.AddCampuslyAuthentication(builder.Configuration);
            builder.Services.AddCampuslyAuthorization();
            builder.Services.AddHttpContextAccessor();
            builder.Services.AddScoped<ICurrentUser, HttpContextCurrentUser>();

            builder.Services.AddDbContext<CampusMarketplaceDbContext>(options =>
                options.UseSqlServer(builder.Configuration.GetConnectionString("CampusMarketplaceDatabase")));

            builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();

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
                app.UseSwaggerUI(options => options.ConfigureCampuslyOAuth(app.Configuration));
            }

            app.UseHttpsRedirection();

            // Authentication must run first so authorization sees the validated principal.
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
