using CampusMarketplace.Data.Context;
using CampusMarketplace.Data.Repositories;
using CampusMarketplace.Domain.Entities;
using CampusMarketplace.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CampusMarketplace.IntegrationTests.Data
{
    [Collection(ApiCollection.Name)]
    public sealed class MessagingRepositoryTests(CampusApiFactory factory) : IAsyncLifetime
    {
        private static readonly DateTime Start = new(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc);

        public Task InitializeAsync()
        {
            return factory.ResetDatabaseAsync();
        }

        public Task DisposeAsync()
        {
            return Task.CompletedTask;
        }

        [Fact]
        public async Task Add_SecondConversationForSameListingAndBuyer_ThrowsDbUpdateException()
        {
            using var scope = factory.Services.CreateScope();
            var conversations = scope.ServiceProvider.GetRequiredService<IConversationRepository>();
            var listing = Guid.NewGuid();
            var buyer = Guid.NewGuid();
            await conversations.Add(NewConversation(listing, buyer, Guid.NewGuid()));

            await Assert.ThrowsAsync<DbUpdateException>(() => conversations.Add(NewConversation(listing, buyer, Guid.NewGuid())));
        }

        [Fact]
        public async Task Add_SameListingDifferentBuyer_Succeeds()
        {
            using var scope = factory.Services.CreateScope();
            var conversations = scope.ServiceProvider.GetRequiredService<IConversationRepository>();
            var listing = Guid.NewGuid();
            var seller = Guid.NewGuid();
            await conversations.Add(NewConversation(listing, Guid.NewGuid(), seller));

            await conversations.Add(NewConversation(listing, Guid.NewGuid(), seller));
        }

        [Fact]
        public async Task GetByListingAndBuyer_ExistingPair_ReturnsIt()
        {
            using var scope = factory.Services.CreateScope();
            var conversations = scope.ServiceProvider.GetRequiredService<IConversationRepository>();
            var listing = Guid.NewGuid();
            var buyer = Guid.NewGuid();
            var added = NewConversation(listing, buyer, Guid.NewGuid());
            await conversations.Add(added);

            var found = await conversations.GetByListingAndBuyer(listing, buyer);

            Assert.Equal(added.Id, found!.Id);
            Assert.Null(await conversations.GetByListingAndBuyer(listing, Guid.NewGuid()));
        }

        [Fact]
        public async Task GetForUser_ReturnsOnlyOwnConversationsNewestFirstWithUnreadFromOtherSideOnly()
        {
            using var scope = factory.Services.CreateScope();
            var conversations = scope.ServiceProvider.GetRequiredService<IConversationRepository>();
            var messages = scope.ServiceProvider.GetRequiredService<IMessageRepository>();
            var me = Guid.NewGuid();
            var other = Guid.NewGuid();

            var older = NewConversation(Guid.NewGuid(), me, other, lastMessageAt: Start);
            var newer = NewConversation(Guid.NewGuid(), Guid.NewGuid(), me, lastMessageAt: Start.AddHours(1));
            var unrelated = NewConversation(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), lastMessageAt: Start.AddHours(2));
            await conversations.Add(older);
            await conversations.Add(newer);
            await conversations.Add(unrelated);

            await messages.Add(NewMessage(older.Id, other, "unread 1", Start));
            await messages.Add(NewMessage(older.Id, other, "unread 2", Start.AddMinutes(1)));
            await messages.Add(NewMessage(older.Id, me, "mine, not counted", Start.AddMinutes(2)));
            await messages.Add(NewMessage(older.Id, other, "already read", Start.AddMinutes(3), readAt: Start.AddMinutes(4)));

            var inbox = await conversations.GetForUser(me);

            Assert.Equal([newer.Id, older.Id], inbox.Select(i => i.Conversation.Id).ToArray());
            Assert.Equal(0, inbox[0].UnreadCount);
            Assert.Equal(2, inbox[1].UnreadCount);
        }

        [Fact]
        public async Task GetPage_OrdersBySentAtAndAppliesSkipAndTake()
        {
            using var scope = factory.Services.CreateScope();
            var conversations = scope.ServiceProvider.GetRequiredService<IConversationRepository>();
            var messages = scope.ServiceProvider.GetRequiredService<IMessageRepository>();
            var conversation = NewConversation(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
            await conversations.Add(conversation);

            // Inserted out of order so ordering has to come from SentAt, not insertion.
            foreach (var minute in new[] { 3, 1, 5, 2, 4 })
            {
                await messages.Add(NewMessage(conversation.Id, conversation.BuyerId, $"m{minute}", Start.AddMinutes(minute)));
            }

            var first = await messages.GetPage(conversation.Id, 1, 2);
            var second = await messages.GetPage(conversation.Id, 2, 2);
            var last = await messages.GetPage(conversation.Id, 3, 2);

            Assert.Equal(["m1", "m2"], first.Select(m => m.Body).ToArray());
            Assert.Equal(["m3", "m4"], second.Select(m => m.Body).ToArray());
            Assert.Equal(["m5"], last.Select(m => m.Body).ToArray());
        }

        [Fact]
        public async Task MarkRead_OnlyUpdatesUnreadMessagesFromTheOtherParticipant()
        {
            using var scope = factory.Services.CreateScope();
            var conversations = scope.ServiceProvider.GetRequiredService<IConversationRepository>();
            var messages = scope.ServiceProvider.GetRequiredService<IMessageRepository>();
            var conversation = NewConversation(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
            await conversations.Add(conversation);
            var earlierRead = Start.AddMinutes(10);
            await messages.Add(NewMessage(conversation.Id, conversation.SellerId, "from seller, unread", Start));
            await messages.Add(NewMessage(conversation.Id, conversation.SellerId, "from seller, read", Start.AddMinutes(1), readAt: earlierRead));
            await messages.Add(NewMessage(conversation.Id, conversation.BuyerId, "from buyer", Start.AddMinutes(2)));

            var readAt = Start.AddHours(1);
            await messages.MarkRead(conversation.Id, conversation.BuyerId, readAt);

            var all = await messages.GetPage(conversation.Id, 1, 10);
            Assert.Equal(readAt, all.Single(m => m.Body == "from seller, unread").ReadAt);
            Assert.Equal(earlierRead, all.Single(m => m.Body == "from seller, read").ReadAt);
            Assert.Null(all.Single(m => m.Body == "from buyer").ReadAt);
            Assert.Equal(0, await messages.CountUnread(conversation.Id, conversation.BuyerId));
            Assert.Equal(1, await messages.CountUnread(conversation.Id, conversation.SellerId));
        }

        [Fact]
        public async Task Add_MessageBodyOver2000Characters_ThrowsDbUpdateException()
        {
            using var scope = factory.Services.CreateScope();
            var conversations = scope.ServiceProvider.GetRequiredService<IConversationRepository>();
            var messages = scope.ServiceProvider.GetRequiredService<IMessageRepository>();
            var conversation = NewConversation(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
            await conversations.Add(conversation);

            await Assert.ThrowsAsync<DbUpdateException>(() =>
                messages.Add(NewMessage(conversation.Id, conversation.BuyerId, new string('x', 2001), Start)));
        }

        [Fact]
        public async Task DeleteConversation_CascadesToItsMessages()
        {
            using var scope = factory.Services.CreateScope();
            var conversations = scope.ServiceProvider.GetRequiredService<IConversationRepository>();
            var messages = scope.ServiceProvider.GetRequiredService<IMessageRepository>();
            var context = scope.ServiceProvider.GetRequiredService<CampusMarketplaceDbContext>();
            var conversation = NewConversation(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
            await conversations.Add(conversation);
            await messages.Add(NewMessage(conversation.Id, conversation.BuyerId, "hello", Start));

            var tracked = await context.Conversations.SingleAsync(c => c.Id == conversation.Id);
            context.Conversations.Remove(tracked);
            await context.SaveChangesAsync();

            Assert.Empty(await context.Messages.Where(m => m.ConversationId == conversation.Id).ToListAsync());
        }

        [Fact]
        public async Task Add_ConversationForListingThatDoesNotExist_Succeeds()
        {
            using var scope = factory.Services.CreateScope();
            var conversations = scope.ServiceProvider.GetRequiredService<IConversationRepository>();

            // No FK to Listings: listings are soft-deleted, so a conversation must outlive (or precede) its row.
            await conversations.Add(NewConversation(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()));
        }

        private static Conversation NewConversation(Guid listingId, Guid buyerId, Guid sellerId, DateTime? lastMessageAt = null)
        {
            return new Conversation
            {
                Id = Guid.NewGuid(),
                ListingId = listingId,
                BuyerId = buyerId,
                SellerId = sellerId,
                CreatedAt = Start,
                LastMessageAt = lastMessageAt ?? Start
            };
        }

        private static Message NewMessage(Guid conversationId, Guid senderId, string body, DateTime sentAt, DateTime? readAt = null)
        {
            return new Message { Id = Guid.NewGuid(), ConversationId = conversationId, SenderId = senderId, Body = body, SentAt = sentAt, ReadAt = readAt };
        }
    }
}
