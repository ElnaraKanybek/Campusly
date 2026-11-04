using CampusMarketplace.Api.Authorization;
using CampusMarketplace.Api.Contracts;
using CampusMarketplace.Api.Services;
using CampusMarketplace.Data.Repositories;
using CampusMarketplace.Domain.Entities;
using CampusMarketplace.Domain.Exceptions;
using NSubstitute;

namespace CampusMarketplace.UnitTests.Services
{
    public class UserServiceTests
    {
        private readonly IUserRepository repository = Substitute.For<IUserRepository>();
        private readonly ICurrentUser currentUser = Substitute.For<ICurrentUser>();
        private readonly UserService service;
        private readonly Guid callerId = Guid.NewGuid();

        public UserServiceTests()
        {
            currentUser.UserId.Returns(callerId);
            currentUser.Email.Returns("Riley.Park@Example.edu");
            service = new UserService(repository, currentUser);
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
    }
}
