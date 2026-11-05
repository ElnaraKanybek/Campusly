using CampusMarketplace.Data.Context;
using CampusMarketplace.Data.Repositories;
using CampusMarketplace.Domain.Entities;
using CampusMarketplace.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CampusMarketplace.IntegrationTests.Data
{
    [Collection(ApiCollection.Name)]
    public sealed class UserIdentitySubjectTests(CampusApiFactory factory) : IAsyncLifetime
    {
        public Task InitializeAsync()
        {
            return factory.ResetDatabaseAsync();
        }

        public Task DisposeAsync()
        {
            return Task.CompletedTask;
        }

        [Fact]
        public async Task GetBySubject_LinkedActiveProfile_ReturnsIt()
        {
            using var scope = factory.Services.CreateScope();
            var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();
            var subject = Guid.NewGuid().ToString();
            await users.Add(NewUser("linked@example.edu", subject));

            var found = await users.GetBySubject(subject);

            Assert.NotNull(found);
            Assert.Equal("linked@example.edu", found.Email);
        }

        [Fact]
        public async Task GetBySubject_UnknownSubject_ReturnsNull()
        {
            using var scope = factory.Services.CreateScope();
            var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();

            Assert.Null(await users.GetBySubject(Guid.NewGuid().ToString()));
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public async Task GetBySubject_BlankSubject_ReturnsNullEvenWhenUnlinkedProfilesExist(string subject)
        {
            using var scope = factory.Services.CreateScope();
            var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();
            await users.Add(NewUser("unlinked@example.edu", string.Empty));

            Assert.Null(await users.GetBySubject(subject));
        }

        [Fact]
        public async Task GetBySubject_DeactivatedProfile_ReturnsNull()
        {
            using var scope = factory.Services.CreateScope();
            var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();
            var subject = Guid.NewGuid().ToString();
            var user = NewUser("gone@example.edu", subject);
            user.IsActive = false;
            await users.Add(user);

            Assert.Null(await users.GetBySubject(subject));
        }

        [Fact]
        public async Task Add_SecondProfileWithSameSubject_ViolatesUniqueIndex()
        {
            using var scope = factory.Services.CreateScope();
            var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();
            var subject = Guid.NewGuid().ToString();
            await users.Add(NewUser("first@example.edu", subject));

            await Assert.ThrowsAsync<DbUpdateException>(() => users.Add(NewUser("second@example.edu", subject)));
        }

        [Fact]
        public async Task Add_SeveralUnlinkedProfiles_AreAllowed()
        {
            using var scope = factory.Services.CreateScope();
            var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();

            await users.Add(NewUser("a@example.edu", string.Empty));
            await users.Add(NewUser("b@example.edu", string.Empty));

            var context = scope.ServiceProvider.GetRequiredService<CampusMarketplaceDbContext>();
            Assert.Equal(2, await context.Users.CountAsync(user => user.IdentitySubject == string.Empty));
        }

        [Fact]
        public void Model_HasNoLocalCredentialTables()
        {
            using var scope = factory.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<CampusMarketplaceDbContext>();

            var tables = context.Model.GetEntityTypes().Select(entity => entity.GetTableName()).ToList();

            Assert.DoesNotContain("Credentials", tables);
            Assert.DoesNotContain("RefreshSessions", tables);
            Assert.DoesNotContain("PasswordResetTokens", tables);
        }

        private static UserProfile NewUser(string email, string subject)
        {
            var now = DateTime.UtcNow;
            return new UserProfile
            {
                Id = Guid.NewGuid(),
                IdentitySubject = subject,
                Email = email,
                FirstName = "Test",
                LastName = "User",
                Campus = "Downtown",
                CreatedAt = now,
                UpdatedAt = now
            };
        }
    }
}
