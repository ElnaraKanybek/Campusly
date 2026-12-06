using CampusMarketplace.Catalog.Api.Authorization;
using CampusMarketplace.Catalog.Api.Contracts;
using CampusMarketplace.Catalog.Api.Services;
using CampusMarketplace.Catalog.Data.Repositories;
using CampusMarketplace.Catalog.Domain.Entities;
using CampusMarketplace.Catalog.Domain.Exceptions;
using CampusMarketplace.Catalog.Data.Storage;
using Microsoft.Extensions.Configuration;
using NSubstitute;

namespace CampusMarketplace.Catalog.UnitTests.Services
{
    public class UserServiceTests
    {
        private readonly IUserRepository repository = Substitute.For<IUserRepository>();
        private readonly ICurrentUser currentUser = Substitute.For<ICurrentUser>();
        private readonly IFileStorage pictureStorage = Substitute.For<IFileStorage>();
        private readonly UserService service;
        private readonly Guid callerId = Guid.NewGuid();
        private readonly string subject;

        public UserServiceTests()
        {
            subject = callerId.ToString();
            currentUser.UserId.Returns(callerId);
            currentUser.Subject.Returns(subject);
            currentUser.Email.Returns("Riley.Park@Example.edu");
            service = new UserService(repository, currentUser, pictureStorage, new ConfigurationBuilder().Build());
        }

        [Fact]
        public async Task Create_ValidRequest_UsesSubAsIdAndTokenEmail()
        {
            var user = await service.Create(new CreateUserRequest(" Riley ", "Park", "Downtown", null, null));

            Assert.Equal(callerId, user.Id);
            Assert.Equal("riley.park@example.edu", user.Email);
            Assert.Equal("Riley", user.FirstName);
            await repository.Received(1).Add(user);
        }

        [Fact]
        public async Task Create_CallerAlreadyHasProfile_ThrowsConflict()
        {
            repository.GetById(callerId).Returns(new UserProfile { Id = callerId, IsActive = false });

            var exception = await Assert.ThrowsAsync<ConflictException>(() => service.Create(new CreateUserRequest("Riley", "Park", "Downtown", null, null)));

            Assert.Equal("You already have a profile.", exception.Message);
            await repository.DidNotReceive().Add(Arg.Any<UserProfile>());
        }

        [Fact]
        public async Task Create_EmailTakenByAnotherProfile_ThrowsConflict()
        {
            repository.GetByEmail("riley.park@example.edu").Returns(new UserProfile { Id = Guid.NewGuid() });

            await Assert.ThrowsAsync<ConflictException>(() => service.Create(new CreateUserRequest("Riley", "Park", "Downtown", null, null)));
        }

        [Fact]
        public async Task Create_TokenWithoutEmail_ThrowsUnauthorized()
        {
            currentUser.Email.Returns((string?)null);

            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.Create(new CreateUserRequest("Riley", "Park", "Downtown", null, null)));
            await repository.DidNotReceive().Add(Arg.Any<UserProfile>());
        }

        [Fact]
        public async Task Create_ValidRequest_StoresTokenSubject()
        {
            var user = await service.Create(new CreateUserRequest("Riley", "Park", "Downtown", null, null));

            Assert.Equal(subject, user.IdentitySubject);
        }

        [Fact]
        public async Task Create_SubjectAlreadyLinked_ThrowsConflict()
        {
            repository.GetBySubject(subject).Returns(new UserProfile { Id = Guid.NewGuid(), IdentitySubject = subject });

            await Assert.ThrowsAsync<ConflictException>(() => service.Create(new CreateUserRequest("Riley", "Park", "Downtown", null, null)));
            await repository.DidNotReceive().Add(Arg.Any<UserProfile>());
        }

        [Fact]
        public async Task Create_InvalidProfile_ThrowsInvalidOperation()
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.Create(new CreateUserRequest(" ", "Park", "Downtown", null, null)));
        }

        [Fact]
        public async Task GetCurrent_ActiveProfile_ReturnsIt()
        {
            var profile = new UserProfile { Id = callerId, IdentitySubject = subject, IsActive = true };
            repository.GetBySubject(subject).Returns(profile);

            Assert.Same(profile, await service.GetCurrent());
        }

        [Fact]
        public async Task GetCurrent_InactiveOrMissing_ReturnsNull()
        {
            Assert.Null(await service.GetCurrent());

            repository.GetBySubject(subject).Returns(new UserProfile { Id = callerId, IsActive = false });

            Assert.Null(await service.GetCurrent());
        }

        [Fact]
        public async Task RequireCurrent_NoProfile_ThrowsNotFoundWithGuidance()
        {
            var exception = await Assert.ThrowsAsync<NotFoundException>(() => service.RequireCurrent());

            Assert.Contains("Create one", exception.Message);
        }

        [Fact]
        public async Task GetById_InactiveUser_ReturnsNull()
        {
            repository.GetById(callerId).Returns(new UserProfile { Id = callerId, IsActive = false });

            Assert.Null(await service.GetById(callerId));
        }

        [Fact]
        public async Task Update_OwnProfile_TrimsAndPersists()
        {
            repository.GetById(callerId).Returns(new UserProfile { Id = callerId, IsActive = true });

            var user = await service.Update(callerId, new UpdateUserRequest(" Sam ", "Lee", "North", " ", "Hi"));

            Assert.Equal("Sam", user!.FirstName);
            Assert.Null(user.PhoneNumber);
            await repository.Received(1).Update(user);
        }

        [Fact]
        public async Task Update_AnotherUsersProfile_ThrowsForbidden()
        {
            var otherId = Guid.NewGuid();
            repository.GetById(otherId).Returns(new UserProfile { Id = otherId, IsActive = true });

            await Assert.ThrowsAsync<ForbiddenException>(() => service.Update(otherId, new UpdateUserRequest("Sam", "Lee", "North", null, null)));
            await repository.DidNotReceive().Update(Arg.Any<UserProfile>());
        }

        [Fact]
        public async Task Update_MissingProfile_ReturnsNull()
        {
            Assert.Null(await service.Update(callerId, new UpdateUserRequest("Sam", "Lee", "North", null, null)));
        }

        [Fact]
        public async Task Delete_OwnProfile_DeactivatesIt()
        {
            var profile = new UserProfile { Id = callerId, IsActive = true };
            repository.GetById(callerId).Returns(profile);

            Assert.True(await service.Delete(callerId));
            Assert.False(profile.IsActive);
            await repository.Received(1).Update(profile);
        }

        [Fact]
        public async Task Delete_AnotherUsersProfile_ThrowsForbidden()
        {
            var otherId = Guid.NewGuid();
            var profile = new UserProfile { Id = otherId, IsActive = true };
            repository.GetById(otherId).Returns(profile);

            await Assert.ThrowsAsync<ForbiddenException>(() => service.Delete(otherId));
            Assert.True(profile.IsActive);
        }

        [Fact]
        public async Task Delete_MissingProfile_ReturnsFalse()
        {
            Assert.False(await service.Delete(callerId));
        }

        [Theory]
        [InlineData(50, true)]
        [InlineData(51, false)]
        public async Task Create_FirstNameLength_ValidOnlyUpTo50(int length, bool valid)
        {
            await AssertCreate(new CreateUserRequest(new string('a', length), "Park", "Downtown", null, null), valid);
        }

        [Theory]
        [InlineData(50, true)]
        [InlineData(51, false)]
        public async Task Create_LastNameLength_ValidOnlyUpTo50(int length, bool valid)
        {
            await AssertCreate(new CreateUserRequest("Riley", new string('a', length), "Downtown", null, null), valid);
        }

        [Theory]
        [InlineData(50, true)]
        [InlineData(51, false)]
        public async Task Create_CampusLength_ValidOnlyUpTo50(int length, bool valid)
        {
            await AssertCreate(new CreateUserRequest("Riley", "Park", new string('a', length), null, null), valid);
        }

        [Theory]
        [InlineData(20, true)]
        [InlineData(21, false)]
        public async Task Create_PhoneLength_ValidOnlyUpTo20(int length, bool valid)
        {
            await AssertCreate(new CreateUserRequest("Riley", "Park", "Downtown", new string('1', length), null), valid);
        }

        [Theory]
        [InlineData(500, true)]
        [InlineData(501, false)]
        public async Task Create_BioLength_ValidOnlyUpTo500(int length, bool valid)
        {
            await AssertCreate(new CreateUserRequest("Riley", "Park", "Downtown", null, new string('b', length)), valid);
        }

        [Theory]
        [InlineData(50, true)]
        [InlineData(51, false)]
        public async Task Update_FirstNameLength_ValidOnlyUpTo50(int length, bool valid)
        {
            repository.GetById(callerId).Returns(new UserProfile { Id = callerId, IsActive = true });
            var request = new UpdateUserRequest(new string('a', length), "Park", "Downtown", null, null);

            if (valid)
            {
                Assert.NotNull(await service.Update(callerId, request));
            }
            else
            {
                await Assert.ThrowsAsync<InvalidOperationException>(() => service.Update(callerId, request));
                await repository.DidNotReceive().Update(Arg.Any<UserProfile>());
            }
        }

        private async Task AssertCreate(CreateUserRequest request, bool valid)
        {
            if (valid)
            {
                await service.Create(request);
                await repository.Received(1).Add(Arg.Any<UserProfile>());
            }
            else
            {
                await Assert.ThrowsAsync<InvalidOperationException>(() => service.Create(request));
                await repository.DidNotReceive().Add(Arg.Any<UserProfile>());
            }
        }
    }
}
