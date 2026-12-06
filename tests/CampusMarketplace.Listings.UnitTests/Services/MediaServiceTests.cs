using CampusMarketplace.Listings.Api.Authorization;
using CampusMarketplace.Listings.Api.Contracts;
using CampusMarketplace.Listings.Api.Services;
using CampusMarketplace.Listings.Data.Repositories;
using CampusMarketplace.Listings.Data.Storage;
using CampusMarketplace.Listings.Domain.Entities;
using CampusMarketplace.Listings.Domain.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace CampusMarketplace.Listings.UnitTests.Services
{
    public class MediaServiceTests
    {
        private const int MaxBytes = 5242880;

        private readonly IMediaRepository repository = Substitute.For<IMediaRepository>();
        private readonly IFileStorage fileStorage = Substitute.For<IFileStorage>();
        private readonly IListingService listingService = Substitute.For<IListingService>();
        private readonly ICurrentUser currentUser = Substitute.For<ICurrentUser>();
        private readonly MediaService service;
        private readonly Guid sellerId = Guid.NewGuid();
        private readonly Listing listing;

        public MediaServiceTests()
        {
            listing = new Listing { Id = Guid.NewGuid(), SellerId = sellerId };
            listingService.GetById(listing.Id).Returns(listing);
            currentUser.UserId.Returns(sellerId);

            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Media:MaxFileSizeBytes"] = MaxBytes.ToString(),
                ["Media:MaxImagesPerListing"] = "8",
                ["Media:AllowedContentTypes:0"] = "image/jpeg",
                ["Media:AllowedContentTypes:1"] = "image/png",
                ["Media:AllowedContentTypes:2"] = "image/webp"
            }).Build();

            service = new MediaService(repository, fileStorage, listingService, configuration, currentUser);
        }

        [Fact]
        public async Task Upload_ValidJpeg_StoresFileAndRecordsTheCallerAsUploader()
        {
            repository.MaxDisplayOrder(listing.Id).Returns(2);

            var asset = await service.Upload(listing.Id, File("C:\\Users\\riley\\textbook.jpg", "image/jpeg", Jpeg(1024)));

            Assert.Equal(sellerId, asset.UploadedByUserId);
            Assert.Equal(listing.Id, asset.ListingId);
            Assert.Equal("textbook.jpg", asset.OriginalFileName);
            Assert.Equal("image/jpeg", asset.ContentType);
            Assert.Equal(1024, asset.SizeBytes);
            Assert.Equal(3, asset.DisplayOrder);
            Assert.Equal($"{asset.Id}.jpg", asset.StoredFileName);
            await fileStorage.Received(1).Save(listing.Id, asset.StoredFileName, Arg.Any<Stream>());
            await repository.Received(1).Add(asset);
        }

        [Theory]
        [InlineData("image/jpeg", ".jpg")]
        [InlineData("image/png", ".png")]
        [InlineData("image/webp", ".webp")]
        public async Task Upload_AllowedTypeWithMatchingSignature_Accepted(string contentType, string extension)
        {
            var asset = await service.Upload(listing.Id, File("photo", contentType, Header(contentType)));

            Assert.EndsWith(extension, asset.StoredFileName);
        }

        [Theory]
        [InlineData("image/gif")]
        [InlineData("application/pdf")]
        [InlineData("text/html")]
        [InlineData("")]
        public async Task Upload_DisallowedContentType_ThrowsAndStoresNothing(string contentType)
        {
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => service.Upload(listing.Id, File("photo", contentType, Jpeg(100))));

            Assert.Contains("is not allowed", exception.Message);
            await fileStorage.DidNotReceive().Save(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<Stream>());
        }

        [Fact]
        public async Task Upload_EmptyFile_Throws()
        {
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => service.Upload(listing.Id, File("photo.jpg", "image/jpeg", [])));

            Assert.Equal("The file is empty.", exception.Message);
        }

        [Fact]
        public async Task Upload_ExactlyTheSizeLimit_Accepted()
        {
            var asset = await service.Upload(listing.Id, File("big.jpg", "image/jpeg", Jpeg(MaxBytes)));

            Assert.Equal(MaxBytes, asset.SizeBytes);
        }

        [Fact]
        public async Task Upload_OneByteOverTheSizeLimit_Throws()
        {
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => service.Upload(listing.Id, File("big.jpg", "image/jpeg", Jpeg(MaxBytes + 1))));

            Assert.Equal($"The file exceeds the maximum size of {MaxBytes} bytes.", exception.Message);
            await fileStorage.DidNotReceive().Save(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<Stream>());
        }

        [Fact]
        public async Task Upload_SignatureDoesNotMatchTheClaimedType_Throws()
        {
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => service.Upload(listing.Id, File("fake.jpg", "image/jpeg", Header("image/png"))));

            Assert.Equal("The file content is not a valid image/jpeg image.", exception.Message);
            await fileStorage.DidNotReceive().Save(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<Stream>());
        }

        [Fact]
        public async Task Upload_TextPosingAsAnImage_Throws()
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.Upload(listing.Id, File("fake.jpg", "image/jpeg", "<html>not an image</html>"u8.ToArray())));
        }

        [Fact]
        public async Task Upload_NinthImage_ThrowsAndStoresNothing()
        {
            repository.CountForListing(listing.Id).Returns(8);

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => service.Upload(listing.Id, File("photo.jpg", "image/jpeg", Jpeg(100))));

            Assert.Equal("A listing can have at most 8 images.", exception.Message);
            await fileStorage.DidNotReceive().Save(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<Stream>());
        }

        [Fact]
        public async Task Upload_EighthImage_Accepted()
        {
            repository.CountForListing(listing.Id).Returns(7);

            await service.Upload(listing.Id, File("photo.jpg", "image/jpeg", Jpeg(100)));

            await repository.Received(1).Add(Arg.Any<MediaAsset>());
        }

        [Fact]
        public async Task Upload_CallerIsNotTheSeller_ThrowsForbiddenBeforeLookingAtTheFile()
        {
            currentUser.UserId.Returns(Guid.NewGuid());

            await Assert.ThrowsAsync<ForbiddenException>(() => service.Upload(listing.Id, File("fake.exe", "application/pdf", [])));

            await fileStorage.DidNotReceive().Save(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<Stream>());
            await repository.DidNotReceive().Add(Arg.Any<MediaAsset>());
        }

        [Fact]
        public async Task Upload_UnknownListing_ThrowsNotFound()
        {
            await Assert.ThrowsAsync<NotFoundException>(() => service.Upload(Guid.NewGuid(), File("photo.jpg", "image/jpeg", Jpeg(100))));
        }

        [Fact]
        public async Task Upload_NoSignedInUser_ThrowsUnauthorized()
        {
            currentUser.UserId.Throws(new UnauthorizedAccessException("A signed-in user is required."));

            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.Upload(listing.Id, File("photo.jpg", "image/jpeg", Jpeg(100))));
        }

        [Fact]
        public async Task Upload_DatabaseInsertFails_DeletesTheStoredFile()
        {
            repository.Add(Arg.Any<MediaAsset>()).Returns(Task.FromException(new InvalidOperationException("database unavailable")));

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.Upload(listing.Id, File("photo.jpg", "image/jpeg", Jpeg(100))));

            await fileStorage.Received(1).Delete(listing.Id, Arg.Is<string>(name => name.EndsWith(".jpg")));
        }

        [Fact]
        public async Task Upload_StorageSaveFails_DeletesThePartialFileAndNeverAddsTheRecord()
        {
            fileStorage.Save(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<Stream>()).Returns(Task.FromException(new IOException("disk full")));

            await Assert.ThrowsAsync<IOException>(() => service.Upload(listing.Id, File("photo.jpg", "image/jpeg", Jpeg(100))));

            await fileStorage.Received(1).Delete(listing.Id, Arg.Is<string>(name => name.EndsWith(".jpg")));
            await repository.DidNotReceive().Add(Arg.Any<MediaAsset>());
        }

        [Fact]
        public async Task Reorder_ValidOrder_RenumbersFromOneAndSaves()
        {
            var assets = Assets(3);
            repository.GetByListing(listing.Id).Returns(assets);

            var result = await service.Reorder(listing.Id, new ReorderRequest([assets[2].Id, assets[0].Id, assets[1].Id]));

            Assert.Equal([assets[2].Id, assets[0].Id, assets[1].Id], result.Select(a => a.Id));
            Assert.Equal([1, 2, 3], result.Select(a => a.DisplayOrder));
            await repository.Received(1).UpdateRange(assets);
        }

        [Fact]
        public async Task Reorder_MissingImage_ThrowsAndSavesNothing()
        {
            var assets = Assets(3);
            repository.GetByListing(listing.Id).Returns(assets);

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.Reorder(listing.Id, new ReorderRequest([assets[0].Id, assets[1].Id])));

            await repository.DidNotReceive().UpdateRange(Arg.Any<List<MediaAsset>>());
        }

        [Fact]
        public async Task Reorder_DuplicateImage_ThrowsAndSavesNothing()
        {
            var assets = Assets(2);
            repository.GetByListing(listing.Id).Returns(assets);

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.Reorder(listing.Id, new ReorderRequest([assets[0].Id, assets[0].Id])));

            await repository.DidNotReceive().UpdateRange(Arg.Any<List<MediaAsset>>());
        }

        [Fact]
        public async Task Reorder_ImageOfAnotherListing_Throws()
        {
            var assets = Assets(2);
            repository.GetByListing(listing.Id).Returns(assets);

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.Reorder(listing.Id, new ReorderRequest([assets[0].Id, Guid.NewGuid()])));
        }

        [Fact]
        public async Task Reorder_NoImagesAndNoIds_ReturnsEmpty()
        {
            repository.GetByListing(listing.Id).Returns([]);

            var result = await service.Reorder(listing.Id, new ReorderRequest(null!));

            Assert.Empty(result);
        }

        [Fact]
        public async Task Reorder_CallerIsNotTheSeller_ThrowsForbidden()
        {
            currentUser.UserId.Returns(Guid.NewGuid());
            repository.GetByListing(listing.Id).Returns(Assets(1));

            await Assert.ThrowsAsync<ForbiddenException>(() => service.Reorder(listing.Id, new ReorderRequest([])));

            await repository.DidNotReceive().UpdateRange(Arg.Any<List<MediaAsset>>());
        }

        [Fact]
        public async Task Reorder_UnknownListing_ThrowsNotFound()
        {
            await Assert.ThrowsAsync<NotFoundException>(() => service.Reorder(Guid.NewGuid(), new ReorderRequest([])));
        }

        [Fact]
        public async Task Delete_Seller_RemovesTheRecordAndTheFile()
        {
            var asset = Assets(1)[0];
            repository.GetById(asset.Id).Returns(asset);

            var deleted = await service.Delete(asset.Id);

            Assert.True(deleted);
            await repository.Received(1).Delete(asset);
            await fileStorage.Received(1).Delete(listing.Id, asset.StoredFileName);
        }

        [Fact]
        public async Task Delete_CallerIsNotTheSeller_ThrowsForbiddenAndKeepsEverything()
        {
            var asset = Assets(1)[0];
            repository.GetById(asset.Id).Returns(asset);
            currentUser.UserId.Returns(Guid.NewGuid());

            await Assert.ThrowsAsync<ForbiddenException>(() => service.Delete(asset.Id));

            await repository.DidNotReceive().Delete(Arg.Any<MediaAsset>());
            await fileStorage.DidNotReceive().Delete(Arg.Any<Guid>(), Arg.Any<string>());
        }

        [Fact]
        public async Task Delete_UnknownImage_ReturnsFalse()
        {
            Assert.False(await service.Delete(Guid.NewGuid()));
        }

        [Fact]
        public async Task Delete_ImageWhoseListingIsGone_ThrowsNotFound()
        {
            var asset = new MediaAsset { Id = Guid.NewGuid(), ListingId = Guid.NewGuid(), StoredFileName = "x.jpg" };
            repository.GetById(asset.Id).Returns(asset);

            await Assert.ThrowsAsync<NotFoundException>(() => service.Delete(asset.Id));

            await repository.DidNotReceive().Delete(Arg.Any<MediaAsset>());
        }

        [Fact]
        public async Task OpenContent_FileMissingFromStorage_ReturnsNull()
        {
            var asset = Assets(1)[0];
            repository.GetById(asset.Id).Returns(asset);
            fileStorage.Open(asset.ListingId, asset.StoredFileName).Returns((Stream?)null);

            Assert.Null(await service.OpenContent(asset.Id));
        }

        private List<MediaAsset> Assets(int count)
        {
            return Enumerable.Range(1, count).Select(i => new MediaAsset
            {
                Id = Guid.NewGuid(),
                ListingId = listing.Id,
                StoredFileName = $"{Guid.NewGuid()}.jpg",
                ContentType = "image/jpeg",
                DisplayOrder = i
            }).ToList();
        }

        private static FormFile File(string fileName, string contentType, byte[] bytes)
        {
            return new FormFile(new MemoryStream(bytes), 0, bytes.Length, "file", fileName)
            {
                Headers = new HeaderDictionary(),
                ContentType = contentType
            };
        }

        private static byte[] Jpeg(int length)
        {
            var bytes = new byte[length];
            byte[] header = [0xFF, 0xD8, 0xFF, 0xE0];
            header.AsSpan(0, Math.Min(header.Length, length)).CopyTo(bytes);
            return bytes;
        }

        private static byte[] Header(string contentType)
        {
            return contentType switch
            {
                "image/png" => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0],
                "image/webp" => [.. "RIFF"u8, 0, 0, 0, 0, .. "WEBP"u8],
                _ => Jpeg(64)
            };
        }
    }
}
