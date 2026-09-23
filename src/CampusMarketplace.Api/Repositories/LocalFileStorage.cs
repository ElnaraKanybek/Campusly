namespace CampusMarketplace.Api.Repositories
{
    public sealed class LocalFileStorage(IWebHostEnvironment environment, IConfiguration configuration) : IFileStorage
    {
        private string Root => Path.Combine(environment.ContentRootPath, configuration["Media:StorageRoot"] ?? "App_Data/uploads");

        public async Task Save(Guid listingId, string storedFileName, Stream content)
        {
            var directory = Path.Combine(Root, listingId.ToString());
            Directory.CreateDirectory(directory);

            await using var file = File.Create(Path.Combine(directory, storedFileName));
            await content.CopyToAsync(file);
        }

        public Stream? Open(Guid listingId, string storedFileName)
        {
            var path = Path.Combine(Root, listingId.ToString(), storedFileName);
            return File.Exists(path) ? File.OpenRead(path) : null;
        }

        public Task Delete(Guid listingId, string storedFileName)
        {
            var path = Path.Combine(Root, listingId.ToString(), storedFileName);
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            return Task.CompletedTask;
        }
    }
}
