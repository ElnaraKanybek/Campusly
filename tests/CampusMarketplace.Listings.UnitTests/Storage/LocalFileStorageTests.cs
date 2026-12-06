using CampusMarketplace.Listings.Data.Storage;

namespace CampusMarketplace.Listings.UnitTests.Storage
{
    // A temp-folder test of infrastructure: the name guard is security-relevant and has no HTTP path to reach it.
    public sealed class LocalFileStorageTests : IDisposable
    {
        private readonly string root = Path.Combine(Path.GetTempPath(), "campusly-storage-tests", Guid.NewGuid().ToString());
        private readonly LocalFileStorage storage;
        private readonly Guid listingId = Guid.NewGuid();

        public LocalFileStorageTests()
        {
            storage = new LocalFileStorage(root);
        }

        public void Dispose()
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }

        [Fact]
        public async Task SaveOpenDelete_PlainName_RoundTripsTheBytes()
        {
            var bytes = new byte[] { 1, 2, 3, 4, 5 };

            await storage.Save(listingId, "photo.jpg", new MemoryStream(bytes));

            await using (var opened = storage.Open(listingId, "photo.jpg"))
            {
                Assert.NotNull(opened);
                var copy = new MemoryStream();
                await opened.CopyToAsync(copy);
                Assert.Equal(bytes, copy.ToArray());
            }

            await storage.Delete(listingId, "photo.jpg");
            Assert.Null(storage.Open(listingId, "photo.jpg"));
        }

        [Fact]
        public void Open_MissingFile_ReturnsNull()
        {
            Assert.Null(storage.Open(listingId, "missing.jpg"));
        }

        [Fact]
        public async Task Delete_MissingFile_DoesNotThrow()
        {
            await storage.Delete(listingId, "missing.jpg");
        }

        [Fact]
        public async Task Save_KeepsFilesInThePerListingFolder()
        {
            await storage.Save(listingId, "photo.jpg", new MemoryStream([1]));

            Assert.True(File.Exists(Path.Combine(root, listingId.ToString(), "photo.jpg")));
        }

        [Theory]
        [InlineData("../evil.jpg")]
        [InlineData("..")]
        [InlineData("..\\evil.jpg")]
        [InlineData("sub/photo.jpg")]
        [InlineData("sub\\photo.jpg")]
        [InlineData("/etc/passwd")]
        [InlineData("C:\\windows\\win.ini")]
        [InlineData("photo\0.jpg")]
        [InlineData("")]
        [InlineData("   ")]
        public async Task EveryOperation_NamesThatCouldLeaveTheFolder_AreRejected(string storedFileName)
        {
            await Assert.ThrowsAsync<ArgumentException>(() => storage.Save(listingId, storedFileName, new MemoryStream([1])));
            Assert.Throws<ArgumentException>(() => storage.Open(listingId, storedFileName));
            await Assert.ThrowsAsync<ArgumentException>(() => storage.Delete(listingId, storedFileName));
        }

        [Fact]
        public async Task Save_TraversalName_WritesNothingOutsideTheRoot()
        {
            await Assert.ThrowsAsync<ArgumentException>(() => storage.Save(listingId, "../evil.jpg", new MemoryStream([1])));

            Assert.False(File.Exists(Path.Combine(root, listingId.ToString(), "..", "evil.jpg")));
            Assert.False(Directory.Exists(root) && Directory.GetFiles(root, "*", SearchOption.AllDirectories).Length > 0);
        }
    }
}
