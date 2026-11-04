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
        private const string Subject = "kc-subject-123";

        private readonly IUserRepository repository = Substitute.For<IUserRepository>();
        private readonly ICurrentUser currentUser = Substitute.For<ICurrentUser>();
        private readonly UserService service;

        public UserServiceTests()
        {
            currentUser.Subject.Returns(Subject);
            currentUser.Email.Returns("Jordan.Lee@Example.edu");
            service = new UserService(repository, currentUser);
        }

        [Fact]
        public async Task Create_SignedInCaller_LinksSubjectAndUsesTokenEmail()
        {
            var user = await service.Create(new CreateUserRequest(" Jordan ", "Lee", "Downtown", null, null));

            Assert.Equal(Subject, user.IdentitySubject);
            Assert.Equal("jordan.lee@example.edu", user.Email);
            Assert.Equal("Jordan", user.FirstName);
            await repository.Received(1).Add(user);
        }

        [Fact]
        public async Task Create_ProfileAlreadyLinkedToSubject_ThrowsConflict()
        {
            repository.GetBySubject(Subject).Returns(new UserProfile { Id = Guid.NewGuid(), IdentitySubject = Subject });

            await Assert.ThrowsAsync<ConflictException>(() => service.Create(new CreateUserRequest("Jordan", "Lee", "Downtown", null, null)));
            await repository.DidNotReceive().Add(Arg.Any<UserProfile>());
        }

        [Fact]
        public async Task Create_TokenWithoutEmail_Throws()
        {
            currentUser.Email.Returns((string?)null);

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.Create(new CreateUserRequest("Jordan", "Lee", "Downtown", null, null)));
        }

        [Fact]
        public async Task RequireCurrent_NoProfileForSubject_ThrowsForbidden()
        {
            var exception = await Assert.ThrowsAsync<ForbiddenException>(() => service.RequireCurrent());

            Assert.Contains("POST /api/users", exception.Message);
        }

        [Fact]
        public async Task GetCurrent_DeactivatedProfile_ReturnsNull()
        {
            repository.GetBySubject(Subject).Returns(new UserProfile { Id = Guid.NewGuid(), IdentitySubject = Subject, IsActive = false });

            Assert.Null(await service.GetCurrent());
        }

        [Fact]
        public async Task Update_SomeoneElsesProfile_ThrowsForbiddenAndLeavesItUnchanged()
        {
            var caller = Profile(Subject);
            var other = Profile("someone-else");

            await Assert.ThrowsAsync<ForbiddenException>(() => service.Update(other.Id, new UpdateUserRequest("Hacked", "Name", "North", null, null)));

            Assert.Equal("Original", other.FirstName);
            await repository.DidNotReceive().Update(Arg.Any<UserProfile>());
        }

        [Fact]
        public async Task Delete_OwnProfile_Deactivates()
        {
            var caller = Profile(Subject);

            Assert.True(await service.Delete(caller.Id));
            Assert.False(caller.IsActive);
        }

        private UserProfile Profile(string subject)
        {
            var user = new UserProfile { Id = Guid.NewGuid(), IdentitySubject = subject, FirstName = "Original", IsActive = true };
            repository.GetById(user.Id).Returns(user);
            repository.GetBySubject(subject).Returns(user);
            return user;
        }
    }
}
