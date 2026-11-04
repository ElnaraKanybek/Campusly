using CampusMarketplace.Api.Authorization;
using CampusMarketplace.Api.Contracts;
using CampusMarketplace.Api.Services;
using CampusMarketplace.Data.Repositories;
using CampusMarketplace.Domain.Entities;
using CampusMarketplace.Domain.Exceptions;
using NSubstitute;

namespace CampusMarketplace.UnitTests.Services
{
    public class ConversationServiceTests
    {
        private readonly IConversationRepository conversations = Substitute.For<IConversationRepository>();
        private readonly IMessageRepository messages = Substitute.For<IMessageRepository>();
        private readonly IListingService listingService = Substitute.For<IListingService>();
        private readonly IUserService userService = Substitute.For<IUserService>();
        private readonly ICurrentUser currentUser = Substitute.For<ICurrentUser>();
        private readonly ConversationService service;
        private readonly Conversation conversation = new() { Id = Guid.NewGuid(), ListingId = Guid.NewGuid(), BuyerId = Guid.NewGuid(), SellerId = Guid.NewGuid() };

        public ConversationServiceTests()
        {
            conversations.GetById(conversation.Id).Returns(conversation);
            service = new ConversationService(conversations, messages, listingService, userService, currentUser);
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
            var listing = new Listing { Id = Guid.NewGuid(), SellerId = Guid.NewGuid() };
            currentUser.UserId.Returns(buyerId);
            listingService.GetById(listing.Id).Returns(listing);
            userService.GetById(buyerId).Returns(new UserProfile { Id = buyerId, IsActive = true });

            var (started, created) = await service.Start(new StartConversationRequest(listing.Id, "Hi!"));

            Assert.True(created);
            Assert.Equal(buyerId, started.BuyerId);
            Assert.Equal(listing.SellerId, started.SellerId);
        }

        [Fact]
        public async Task Start_CallerIsSeller_Throws()
        {
            var listing = new Listing { Id = Guid.NewGuid(), SellerId = Guid.NewGuid() };
            currentUser.UserId.Returns(listing.SellerId);
            listingService.GetById(listing.Id).Returns(listing);
            userService.GetById(listing.SellerId).Returns(new UserProfile { Id = listing.SellerId, IsActive = true });

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => service.Start(new StartConversationRequest(listing.Id, null)));

            Assert.Equal("Sellers cannot start a conversation about their own listing.", exception.Message);
        }
    }
}
