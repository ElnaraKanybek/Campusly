namespace CampusMarketplace.Client.Services
{
    // What the photo picker checks before uploading. The values mirror the API's Media settings so the browser can
    // refuse early; the API stays the authority and its message is shown if the two ever drift.
    public sealed record MediaLimits(int MaxPhotos, long MaxBytes, string[] AllowedTypes)
    {
        public static MediaLimits From(IConfiguration configuration)
        {
            var section = configuration.GetSection("Media");
            return new MediaLimits(
                section.GetValue("MaxPhotos", 8),
                section.GetValue("MaxBytes", 5L * 1024 * 1024),
                section.GetSection("AllowedTypes").Get<string[]>() is { Length: > 0 } types ? types : ["image/jpeg", "image/png", "image/webp"]);
        }
    }
}
