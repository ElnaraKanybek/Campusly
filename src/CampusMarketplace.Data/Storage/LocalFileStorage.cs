namespace CampusMarketplace.Data.Storage
{
    // The host resolves the root path so this layer stays free of ASP.NET Core hosting types.
    public sealed class LocalFileStorage(string rootPath) : IFileStorage
    {
        public async Task Save(Guid listingId, string storedFileName, Stream content)
        {
            var path = ResolvePath(listingId, storedFileName);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await using var file = File.Create(path);
            await content.CopyToAsync(file);
        }

        public Stream? Open(Guid listingId, string storedFileName)
        {
            var path = ResolvePath(listingId, storedFileName);
            return File.Exists(path) ? File.OpenRead(path) : null;
        }

        public Task Delete(Guid listingId, string storedFileName)
        {
            var path = ResolvePath(listingId, storedFileName);
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            return Task.CompletedTask;
        }

        // The service generates stored names today; this keeps the storage layer safe even if that changes.
        private string ResolvePath(Guid listingId, string storedFileName)
        {
            if (string.IsNullOrWhiteSpace(storedFileName)
                || storedFileName.Contains("..")
                || storedFileName.IndexOfAny(['/', '\\']) >= 0
                || storedFileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                throw new ArgumentException("A stored file name must be a plain file name.", nameof(storedFileName));
            }

            var root = Path.GetFullPath(rootPath);
            var path = Path.GetFullPath(Path.Combine(root, listingId.ToString(), storedFileName));
            if (!path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            {
                throw new ArgumentException("The file path must stay inside the storage root.", nameof(storedFileName));
            }

            return path;
        }
    }
}
