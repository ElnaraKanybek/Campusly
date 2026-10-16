namespace CampusMarketplace.Data.Repositories
{
    // The host resolves the root path so this layer stays free of ASP.NET Core hosting types.
    public sealed class LocalFileStorage(string rootPath) : IFileStorage
    {
        public async Task Save(Guid listingId, string storedFileName, Stream content)
        {
            var directory = Path.Combine(rootPath, listingId.ToString());
            Directory.CreateDirectory(directory);

            await using var file = File.Create(Path.Combine(directory, storedFileName));
            await content.CopyToAsync(file);
        }

        public Stream? Open(Guid listingId, string storedFileName)
        {
            var path = Path.Combine(rootPath, listingId.ToString(), storedFileName);
            return File.Exists(path) ? File.OpenRead(path) : null;
        }

        public Task Delete(Guid listingId, string storedFileName)
        {
            var path = Path.Combine(rootPath, listingId.ToString(), storedFileName);
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            return Task.CompletedTask;
        }
    }
}
