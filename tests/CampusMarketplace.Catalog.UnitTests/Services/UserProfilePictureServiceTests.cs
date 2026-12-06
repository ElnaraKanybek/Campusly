using CampusMarketplace.Catalog.Api.Authorization;
using CampusMarketplace.Catalog.Api.Services;
using CampusMarketplace.Catalog.Data.Repositories;
using CampusMarketplace.Catalog.Data.Storage;
using CampusMarketplace.Catalog.Domain.Entities;
using CampusMarketplace.Catalog.Domain.Exceptions;
using CampusMarketplace.TestSupport;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace CampusMarketplace.Catalog.UnitTests.Services
{
    public class UserProfilePictureServiceTests
    {
        private const int MaxBytes = 4096;

        private readonly IUserRepository repository = Substitute.For<IUserRepository>();
        private readonly IFileStorage pictureStorage = Substitute.For<IFileStorage>();
        private readonly ICurrentUser currentUser = Substitute.For<ICurrentUser>();
        private readonly UserService service;
        private readonly Guid callerId = Guid.NewGuid();
        private readonly UserProfile profile;

        public UserProfilePictureServiceTests()
        {
            profile = new UserProfile { Id = callerId, IdentitySubject = callerId.ToString(), IsActive = true };
            currentUser.UserId.Returns(callerId);
            currentUser.Subject.Returns(callerId.ToString());
            repository.GetBySubject(callerId.ToString()).Returns(profile);

            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ProfilePicture:MaxFileSizeBytes"] = MaxBytes.ToString(),
                ["ProfilePicture:AllowedContentTypes:0"] = "image/jpeg",
                ["ProfilePicture:AllowedContentTypes:1"] = "image/png"
            }).Build();
            service = new UserService(repository, currentUser, pictureStorage, configuration);
        }

        [Fact]
        public async Task SetProfilePicture_ValidPng_StoresUnderTheCallerAndRecordsTheReference()
        {
            var user = await service.SetProfilePicture(File("image/png", TestImages.Png(300)));

            Assert.EndsWith(".png", user.ProfilePictureFileName);
            Assert.Equal("image/png", user.ProfilePictureContentType);
            await pictureStorage.Received(1).Save(callerId, user.ProfilePictureFileName!, Arg.Any<Stream>());
            await repository.Received(1).Update(profile);
        }

        [Fact]
        public async Task SetProfilePicture_ReplacingAnExistingPicture_DeletesTheOldFileAfterTheProfileIsUpdated()
        {
            profile.ProfilePictureFileName = "old.jpg";
            profile.ProfilePictureContentType = "image/jpeg";

            var user = await service.SetProfilePicture(File("image/png", TestImages.Png()));

            Received.InOrder(() =>
            {
                repository.Update(profile);
                pictureStorage.Delete(callerId, "old.jpg");
            });
            Assert.NotEqual("old.jpg", user.ProfilePictureFileName);
        }

        [Fact]
        public async Task SetProfilePicture_CallerHasNoProfile_ThrowsNotFoundAndStoresNothing()
        {
            repository.GetBySubject(callerId.ToString()).Returns((UserProfile?)null);

            await Assert.ThrowsAsync<NotFoundException>(() => service.SetProfilePicture(File("image/png", TestImages.Png())));

            await AssertNothingChanged();
        }

        [Theory]
        [InlineData("image/gif")]
        [InlineData("image/webp")]
        [InlineData("text/html")]
        public async Task SetProfilePicture_TypeNotInTheConfiguredList_IsRejectedAndTheProfileIsUntouched(string contentType)
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.SetProfilePicture(File(contentType, TestImages.Webp())));

            await AssertNothingChanged();
        }

        [Fact]
        public async Task SetProfilePicture_OverTheLimit_IsRejectedAndTheProfileIsUntouched()
        {
            profile.ProfilePictureFileName = "keep.jpg";

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.SetProfilePicture(File("image/jpeg", TestImages.Jpeg(MaxBytes + 1))));

            Assert.Equal("keep.jpg", profile.ProfilePictureFileName);
            await AssertNothingChanged();
        }

        [Fact]
        public async Task SetProfilePicture_ContentTypeLiesAboutTheBytes_IsRejectedAndTheProfileIsUntouched()
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.SetProfilePicture(File("image/png", TestImages.NotAnImage())));

            await AssertNothingChanged();
        }

        [Fact]
        public async Task SetProfilePicture_MalformedImage_IsRejectedAndTheProfileIsUntouched()
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.SetProfilePicture(File("image/jpeg", TestImages.TruncatedJpeg())));

            await AssertNothingChanged();
        }

        [Fact]
        public async Task SetProfilePicture_StorageFails_ThrowsAGenericErrorAndTheProfileIsUntouched()
        {
            profile.ProfilePictureFileName = "keep.jpg";
            pictureStorage.Save(default, default!, default!).ReturnsForAnyArgs(Task.FromException(new IOException(@"\\fileserver01\private; password=hunter2")));

            var exception = await Assert.ThrowsAsync<DependencyUnavailableException>(() => service.SetProfilePicture(File("image/png", TestImages.Png())));

            Assert.DoesNotContain("hunter2", exception.Message);
            Assert.DoesNotContain("fileserver01", exception.Message);
            Assert.Equal("keep.jpg", profile.ProfilePictureFileName);
            await repository.DidNotReceiveWithAnyArgs().Update(default!);
        }

        [Fact]
        public async Task SetProfilePicture_DatabaseFailsAfterTheFileIsSaved_RemovesTheNewFileAndRethrows()
        {
            repository.Update(profile).ThrowsAsync(new InvalidOperationException("db down"));

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.SetProfilePicture(File("image/png", TestImages.Png())));

            await pictureStorage.Received(1).Delete(callerId, Arg.Is<string>(name => name.EndsWith(".png")));
        }

        [Fact]
        public async Task SetProfilePicture_CleanupOfTheOldFileFails_StillSucceeds()
        {
            profile.ProfilePictureFileName = "old.jpg";
            pictureStorage.Delete(callerId, "old.jpg").ThrowsAsync(new IOException("locked"));

            var user = await service.SetProfilePicture(File("image/png", TestImages.Png()));

            Assert.EndsWith(".png", user.ProfilePictureFileName);
        }

        [Fact]
        public async Task SetProfilePicture_StorageFailsMidWrite_RemovesTheTruncatedFile()
        {
            pictureStorage.Save(default, default!, default!).ReturnsForAnyArgs(Task.FromException(new IOException("disk full")));

            await Assert.ThrowsAsync<DependencyUnavailableException>(() => service.SetProfilePicture(File("image/png", TestImages.Png())));

            await pictureStorage.Received(1).Delete(callerId, Arg.Is<string>(name => name.EndsWith(".png")));
        }

        [Fact]
        public async Task Delete_UserWithAPicture_RemovesTheFileAndTheReferenceWithTheAccount()
        {
            profile.ProfilePictureFileName = "me.png";
            profile.ProfilePictureContentType = "image/png";
            repository.GetById(callerId).Returns(profile);

            var deleted = await service.Delete(callerId);

            Assert.True(deleted);
            Assert.False(profile.IsActive);
            Assert.Null(profile.ProfilePictureFileName);
            await pictureStorage.Received(1).Delete(callerId, "me.png");
        }

        [Fact]
        public async Task Delete_PictureCleanupFails_StillDeactivatesTheAccount()
        {
            profile.ProfilePictureFileName = "me.png";
            repository.GetById(callerId).Returns(profile);
            pictureStorage.Delete(callerId, "me.png").ThrowsAsync(new IOException("locked"));

            Assert.True(await service.Delete(callerId));
            Assert.False(profile.IsActive);
        }

        [Fact]
        public async Task OpenProfilePicture_NoPicture_ReturnsNull()
        {
            Assert.Null(await service.OpenProfilePicture());
        }

        [Fact]
        public async Task OpenProfilePicture_WithPicture_ReadsOnlyTheCallersFolder()
        {
            profile.ProfilePictureFileName = "me.png";
            profile.ProfilePictureContentType = "image/png";
            pictureStorage.Open(callerId, "me.png").Returns(new MemoryStream([1, 2, 3]));

            var picture = await service.OpenProfilePicture();

            Assert.Equal("image/png", picture!.ContentType);
            pictureStorage.Received(1).Open(callerId, "me.png");
        }

        [Fact]
        public async Task OpenProfilePicture_StorageFails_ThrowsAGenericError()
        {
            profile.ProfilePictureFileName = "me.png";
            profile.ProfilePictureContentType = "image/png";
            pictureStorage.Open(callerId, "me.png").Throws(new UnauthorizedAccessException(@"Access to C:\secrets\store is denied"));

            var exception = await Assert.ThrowsAsync<DependencyUnavailableException>(() => service.OpenProfilePicture());

            Assert.DoesNotContain("secrets", exception.Message);
        }

        [Fact]
        public async Task RemoveProfilePicture_WithPicture_ClearsTheReferenceThenDeletesTheFile()
        {
            profile.ProfilePictureFileName = "me.png";
            profile.ProfilePictureContentType = "image/png";

            var removed = await service.RemoveProfilePicture();

            Assert.True(removed);
            Assert.Null(profile.ProfilePictureFileName);
            Assert.Null(profile.ProfilePictureContentType);
            Received.InOrder(() =>
            {
                repository.Update(profile);
                pictureStorage.Delete(callerId, "me.png");
            });
        }

        [Fact]
        public async Task RemoveProfilePicture_NoPicture_ReturnsFalse()
        {
            Assert.False(await service.RemoveProfilePicture());
        }

        private async Task AssertNothingChanged()
        {
            await pictureStorage.DidNotReceiveWithAnyArgs().Save(default, default!, default!);
            await repository.DidNotReceiveWithAnyArgs().Update(default!);
        }

        private static FormFile File(string contentType, byte[] bytes)
        {
            var stream = new MemoryStream(bytes);
            return new FormFile(stream, 0, bytes.Length, "file", "avatar") { Headers = new HeaderDictionary(), ContentType = contentType };
        }
    }
}
