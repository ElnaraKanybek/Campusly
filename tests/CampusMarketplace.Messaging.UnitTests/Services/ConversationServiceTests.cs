using CampusMarketplace.Contracts.Catalog;
using CampusMarketplace.Contracts.Listings;
using CampusMarketplace.Messaging.Api.Authorization;
using CampusMarketplace.Messaging.Api.Clients;
using CampusMarketplace.Messaging.Api.Contracts;
using CampusMarketplace.Messaging.Api.Services;
using CampusMarketplace.Messaging.Data.Repositories;
using CampusMarketplace.Messaging.Domain.Entities;
using CampusMarketplace.Messaging.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace CampusMarketplace.Messaging.UnitTests.Services
{
    public class ConversationServiceTests
    {
        private readonly IConversationRepository conversations = Substitute.For<IConversationRepository>();
        private readonly IMessageRepository messages = Substitute.For<IMessageRepository>();
        private readonly IListingsClient listingsClient = Substitute.For<IListingsClient>();
        private readonly ICatalogClient catalogClient = Substitute.For<ICatalogClient>();
        private readonly ICurrentUser currentUser = Substitute.For<ICurrentUser>();
        private readonly ConversationService service;
        private readonly Conversation conversation = new() { Id = Guid.NewGuid(), ListingId = Guid.NewGuid(), BuyerId = Guid.NewGuid(), SellerId = Guid.NewGuid() };

        public ConversationServiceTests()
        {
            conversations.GetById(conversation.Id).Returns(conversation);
            service = new ConversationService(conversations, messages, listingsClient, catalogClient, currentUser);
        }

        [Fact]
        public async Task GetById_NonParticipant_ThrowsForbidden()
        {
            currentUser.UserId.Returns(Guid.NewGuid());

            await Assert.ThrowsAsync<ForbiddenException>(() => service.GetById(conversation.Id));
        }

        [Fact]
        public async Task GetById_Participant_ReturnsUnreadCountForCaller()
        {
            currentUser.UserId.Returns(conversation.SellerId);
            messages.CountUnread(conversation.Id, conversation.SellerId).Returns(3);

            var result = await service.GetById(conversation.Id);

            Assert.NotNull(result);
            Assert.Equal(3, result.UnreadCount);
        }

        [Fact]
        public async Task Messages_NonParticipant_ThrowsForbidden()
        {
            currentUser.UserId.Returns(Guid.NewGuid());

            await Assert.ThrowsAsync<ForbiddenException>(() => service.Messages(conversation.Id, 1, 50));
        }

        [Fact]
        public async Task Send_NonParticipant_ThrowsForbidden()
        {
            currentUser.UserId.Returns(Guid.NewGuid());

            await Assert.ThrowsAsync<ForbiddenException>(() => service.Send(conversation.Id, new SendMessageRequest("Still available?")));
            await messages.DidNotReceive().Add(Arg.Any<Message>());
        }

        [Fact]
        public async Task Send_Participant_SenderIsCaller()
        {
            currentUser.UserId.Returns(conversation.BuyerId);

            var message = await service.Send(conversation.Id, new SendMessageRequest("Still available?"));

            Assert.NotNull(message);
            Assert.Equal(conversation.BuyerId, message.SenderId);
        }

        [Fact]
        public async Task MarkRead_NonParticipant_ThrowsForbidden()
        {
            currentUser.UserId.Returns(Guid.NewGuid());

            await Assert.ThrowsAsync<ForbiddenException>(() => service.MarkRead(conversation.Id));
            await messages.DidNotReceive().MarkRead(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<DateTime>());
        }

        [Fact]
        public async Task Start_NewConversation_BuyerIsCaller()
        {
            var buyerId = Guid.NewGuid();
            var listing = ListingDto();
            currentUser.UserId.Returns(buyerId);
            listingsClient.GetListing(listing.Id, Arg.Any<CancellationToken>()).Returns(listing);
            catalogClient.GetUser(buyerId, Arg.Any<CancellationToken>()).Returns(UserDto(buyerId));

            var (started, created) = await service.Start(new StartConversationRequest(listing.Id, "Hi!"));

            Assert.True(created);
            Assert.Equal(buyerId, started.BuyerId);
            Assert.Equal(listing.SellerId, started.SellerId);
        }

        [Fact]
        public async Task Start_CallerIsSeller_Throws()
        {
            var listing = ListingDto();
            currentUser.UserId.Returns(listing.SellerId);
            listingsClient.GetListing(listing.Id, Arg.Any<CancellationToken>()).Returns(listing);
            catalogClient.GetUser(listing.SellerId, Arg.Any<CancellationToken>()).Returns(UserDto(listing.SellerId));

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => service.Start(new StartConversationRequest(listing.Id, null)));

            Assert.Equal("Sellers cannot start a conversation about their own listing.", exception.Message);
        }

        [Fact]
        public async Task GetForUser_UsesTheCallersId()
        {
            var me = Guid.NewGuid();
            currentUser.UserId.Returns(me);
            var inbox = new List<ConversationWithUnread> { new() { Conversation = conversation, UnreadCount = 2 } };
            conversations.GetForUser(me).Returns(inbox);

            Assert.Same(inbox, await service.GetForUser());
        }

        [Fact]
        public async Task GetById_UnknownConversation_ReturnsNull()
        {
            currentUser.UserId.Returns(conversation.BuyerId);

            Assert.Null(await service.GetById(Guid.NewGuid()));
        }

        [Fact]
        public async Task Start_UnknownListing_ThrowsNotFound()
        {
            currentUser.UserId.Returns(Guid.NewGuid());

            await Assert.ThrowsAsync<NotFoundException>(() => service.Start(new StartConversationRequest(Guid.NewGuid(), "Hi")));
            await conversations.DidNotReceive().Add(Arg.Any<Conversation>());
        }

        [Fact]
        public async Task Start_CallerWithoutProfile_ThrowsNotFound()
        {
            var listing = ListingDto();
            currentUser.UserId.Returns(Guid.NewGuid());
            listingsClient.GetListing(listing.Id, Arg.Any<CancellationToken>()).Returns(listing);

            await Assert.ThrowsAsync<NotFoundException>(() => service.Start(new StartConversationRequest(listing.Id, null)));
        }

        [Fact]
        public async Task Start_EmptyListingId_ThrowsBeforeLookingUpTheListing()
        {
            currentUser.UserId.Returns(Guid.NewGuid());

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.Start(new StartConversationRequest(Guid.Empty, null)));
            await listingsClient.DidNotReceive().GetListing(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Start_InitialMessageOver2000_Throws()
        {
            currentUser.UserId.Returns(Guid.NewGuid());

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.Start(new StartConversationRequest(Guid.NewGuid(), new string('a', 2001))));
        }

        [Fact]
        public async Task Start_NewConversationWithInitialMessage_StoresItTrimmedFromTheBuyer()
        {
            var (buyerId, listing) = ArrangeStart();

            var (started, _) = await service.Start(new StartConversationRequest(listing.Id, "  Hi there  "));

            var message = Assert.Single(started.Messages);
            Assert.Equal("Hi there", message.Body);
            Assert.Equal(buyerId, message.SenderId);
            await conversations.Received(1).Add(started);
        }

        [Fact]
        public async Task Start_NewConversationWithBlankInitialMessage_StoresNoMessage()
        {
            var (_, listing) = ArrangeStart();

            var (started, created) = await service.Start(new StartConversationRequest(listing.Id, "   "));

            Assert.True(created);
            Assert.Empty(started.Messages);
        }

        [Fact]
        public async Task Start_ExistingConversation_ReusesItAndAddsTheMessage()
        {
            var (buyerId, listing) = ArrangeStart();
            var existing = new Conversation { Id = Guid.NewGuid(), ListingId = listing.Id, BuyerId = buyerId, SellerId = listing.SellerId };
            conversations.GetByListingAndBuyer(listing.Id, buyerId).Returns(existing);

            var (started, created) = await service.Start(new StartConversationRequest(listing.Id, "Following up"));

            Assert.False(created);
            Assert.Same(existing, started);
            await messages.Received(1).Add(Arg.Is<Message>(m => m.ConversationId == existing.Id && m.SenderId == buyerId && m.Body == "Following up"));
            await conversations.Received(1).Update(existing);
            await conversations.DidNotReceive().Add(Arg.Any<Conversation>());
        }

        [Fact]
        public async Task Start_ExistingConversationWithoutMessage_ReusesItWithoutWriting()
        {
            var (buyerId, listing) = ArrangeStart();
            conversations.GetByListingAndBuyer(listing.Id, buyerId)
                .Returns(new Conversation { Id = Guid.NewGuid(), ListingId = listing.Id, BuyerId = buyerId, SellerId = listing.SellerId });

            var (_, created) = await service.Start(new StartConversationRequest(listing.Id, null));

            Assert.False(created);
            await messages.DidNotReceive().Add(Arg.Any<Message>());
            await conversations.DidNotReceive().Update(Arg.Any<Conversation>());
        }

        [Fact]
        public async Task Start_DuplicateInsertRace_ThrowsConflict()
        {
            var (_, listing) = ArrangeStart();
            conversations.Add(Arg.Any<Conversation>()).Returns(Task.FromException(new DbUpdateException()));

            await Assert.ThrowsAsync<ConflictException>(() => service.Start(new StartConversationRequest(listing.Id, "Hi")));
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("\t\n")]
        public async Task Send_EmptyOrWhitespaceBody_ThrowsBeforeTouchingTheRepository(string body)
        {
            currentUser.UserId.Returns(conversation.BuyerId);

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.Send(conversation.Id, new SendMessageRequest(body)));
            await messages.DidNotReceive().Add(Arg.Any<Message>());
        }

        [Fact]
        public async Task Send_Body2000Characters_IsAccepted()
        {
            currentUser.UserId.Returns(conversation.BuyerId);

            var sent = await service.Send(conversation.Id, new SendMessageRequest(new string('a', 2000)));

            Assert.NotNull(sent);
        }

        [Fact]
        public async Task Send_Body2001Characters_Throws()
        {
            currentUser.UserId.Returns(conversation.BuyerId);

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.Send(conversation.Id, new SendMessageRequest(new string('a', 2001))));
            await messages.DidNotReceive().Add(Arg.Any<Message>());
        }

        [Fact]
        public async Task Send_ValidBody_TrimsItAndBumpsLastMessageAt()
        {
            currentUser.UserId.Returns(conversation.SellerId);
            var before = conversation.LastMessageAt;

            var sent = await service.Send(conversation.Id, new SendMessageRequest("  Still here  "));

            Assert.Equal("Still here", sent!.Body);
            Assert.Equal(conversation.SellerId, sent.SenderId);
            Assert.True(conversation.LastMessageAt > before);
            await conversations.Received(1).Update(conversation);
        }

        [Fact]
        public async Task Send_UnknownConversation_ReturnsNull()
        {
            currentUser.UserId.Returns(conversation.BuyerId);

            Assert.Null(await service.Send(Guid.NewGuid(), new SendMessageRequest("hi")));
        }

        [Theory]
        [InlineData(0, 50)]
        [InlineData(-1, 50)]
        [InlineData(1, 0)]
        [InlineData(1, 101)]
        public async Task Messages_InvalidPaging_Throws(int page, int pageSize)
        {
            currentUser.UserId.Returns(conversation.BuyerId);

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.Messages(conversation.Id, page, pageSize));
        }

        [Fact]
        public async Task Messages_Participant_ReturnsTheRequestedPage()
        {
            currentUser.UserId.Returns(conversation.BuyerId);
            var page = new List<Message> { new() { Body = "hi" } };
            messages.GetPage(conversation.Id, 2, 100).Returns(page);

            Assert.Same(page, await service.Messages(conversation.Id, 2, 100));
        }

        [Fact]
        public async Task Messages_UnknownConversation_ReturnsNull()
        {
            currentUser.UserId.Returns(conversation.BuyerId);

            Assert.Null(await service.Messages(Guid.NewGuid(), 1, 50));
        }

        [Fact]
        public async Task MarkRead_Buyer_MarksAsTheCallerSoTheRepositorySkipsTheirOwnMessages()
        {
            currentUser.UserId.Returns(conversation.BuyerId);

            Assert.True(await service.MarkRead(conversation.Id));

            await messages.Received(1).MarkRead(conversation.Id, conversation.BuyerId, Arg.Any<DateTime>());
            await messages.DidNotReceive().MarkRead(Arg.Any<Guid>(), conversation.SellerId, Arg.Any<DateTime>());
        }

        [Fact]
        public async Task MarkRead_UnknownConversation_ReturnsFalse()
        {
            currentUser.UserId.Returns(conversation.BuyerId);

            Assert.False(await service.MarkRead(Guid.NewGuid()));
        }

        private (Guid BuyerId, ListingContractDto Listing) ArrangeStart()
        {
            var buyerId = Guid.NewGuid();
            var listing = ListingDto();
            currentUser.UserId.Returns(buyerId);
            listingsClient.GetListing(listing.Id, Arg.Any<CancellationToken>()).Returns(listing);
            catalogClient.GetUser(buyerId, Arg.Any<CancellationToken>()).Returns(UserDto(buyerId));
            return (buyerId, listing);
        }

        private static ListingContractDto ListingDto()
        {
            var now = DateTime.UtcNow;
            return new ListingContractDto(Guid.NewGuid(), "Desk lamp", "Works", 20m, "Good", 1, Guid.NewGuid(), "North", now, now);
        }

        private static UserSummaryContractDto UserDto(Guid id)
        {
            return new UserSummaryContractDto(id, "Alex", "Buyer", "North");
        }
    }
}
