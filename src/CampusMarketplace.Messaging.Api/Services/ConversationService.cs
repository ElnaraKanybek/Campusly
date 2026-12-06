using CampusMarketplace.Messaging.Api.Authorization;
using CampusMarketplace.Messaging.Api.Clients;
using CampusMarketplace.Messaging.Api.Contracts;
using CampusMarketplace.Messaging.Data.Repositories;
using CampusMarketplace.Messaging.Domain.Entities;
using CampusMarketplace.Messaging.Domain.Exceptions;
using CampusMarketplace.Messaging.Domain.Services;
using Microsoft.EntityFrameworkCore;

namespace CampusMarketplace.Messaging.Api.Services
{
    public sealed class ConversationService(
        IConversationRepository conversations,
        IMessageRepository messages,
        IListingsClient listingsClient,
        ICatalogClient catalogClient,
        ICurrentUser currentUser) : IConversationService
    {
        public async Task<List<ConversationWithUnread>> GetForUser()
        {
            return await conversations.GetForUser(currentUser.UserId);
        }

        public async Task<ConversationWithUnread?> GetById(Guid id)
        {
            var userId = currentUser.UserId;
            var conversation = await conversations.GetById(id);
            if (conversation is null)
            {
                return null;
            }

            ConversationRules.EnsureParticipant(conversation, userId);
            return new ConversationWithUnread
            {
                Conversation = conversation,
                UnreadCount = await messages.CountUnread(id, userId)
            };
        }

        public async Task<(Conversation Conversation, bool Created)> Start(StartConversationRequest request)
        {
            var buyerId = currentUser.UserId;
            ConversationRules.ValidateStart(request.ListingId, buyerId, request.InitialMessage);

            var listing = await listingsClient.GetListing(request.ListingId)
                ?? throw new NotFoundException($"Listing {request.ListingId} does not exist.");

            if (await catalogClient.GetUser(buyerId) is null)
            {
                throw new NotFoundException($"Buyer {buyerId} does not exist.");
            }

            ConversationRules.ValidateStart(request.ListingId, buyerId, request.InitialMessage, listing.SellerId);

            var now = DateTime.UtcNow;
            var existing = await conversations.GetByListingAndBuyer(request.ListingId, buyerId);
            if (existing is not null)
            {
                if (!string.IsNullOrWhiteSpace(request.InitialMessage))
                {
                    await messages.Add(NewMessage(existing.Id, buyerId, request.InitialMessage, now));
                    existing.LastMessageAt = now;
                    await conversations.Update(existing);
                }

                return (existing, false);
            }

            var conversation = new Conversation
            {
                Id = Guid.NewGuid(),
                ListingId = request.ListingId,
                BuyerId = buyerId,
                SellerId = listing.SellerId,
                CreatedAt = now,
                LastMessageAt = now
            };

            if (!string.IsNullOrWhiteSpace(request.InitialMessage))
            {
                conversation.Messages.Add(NewMessage(conversation.Id, buyerId, request.InitialMessage, now));
            }

            try
            {
                await conversations.Add(conversation);
            }
            catch (DbUpdateException)
            {
                // The unique (ListingId, BuyerId) index rejected a concurrent duplicate.
                throw new ConflictException("A conversation for this listing and buyer was just created. Please retry.");
            }

            return (conversation, true);
        }

        public async Task<List<Message>?> Messages(Guid id, int page, int pageSize)
        {
            if (page < 1)
            {
                throw new InvalidOperationException("Page must be 1 or greater.");
            }

            if (pageSize < 1 || pageSize > 100)
            {
                throw new InvalidOperationException("PageSize must be between 1 and 100.");
            }

            var conversation = await conversations.GetById(id);
            if (conversation is null)
            {
                return null;
            }

            ConversationRules.EnsureParticipant(conversation, currentUser.UserId);
            return await messages.GetPage(id, page, pageSize);
        }

        public async Task<Message?> Send(Guid id, SendMessageRequest request)
        {
            ConversationRules.ValidateBody(request.Body);

            var conversation = await conversations.GetById(id);
            if (conversation is null)
            {
                return null;
            }

            var senderId = currentUser.UserId;
            ConversationRules.EnsureParticipant(conversation, senderId);

            var now = DateTime.UtcNow;
            var message = NewMessage(id, senderId, request.Body, now);
            await messages.Add(message);

            conversation.LastMessageAt = now;
            await conversations.Update(conversation);
            return message;
        }

        public async Task<bool> MarkRead(Guid id)
        {
            var conversation = await conversations.GetById(id);
            if (conversation is null)
            {
                return false;
            }

            var readerId = currentUser.UserId;
            ConversationRules.EnsureParticipant(conversation, readerId);
            await messages.MarkRead(id, readerId, DateTime.UtcNow);
            return true;
        }

        private static Message NewMessage(Guid conversationId, Guid senderId, string body, DateTime sentAt)
        {
            return new Message
            {
                Id = Guid.NewGuid(),
                ConversationId = conversationId,
                SenderId = senderId,
                Body = body.Trim(),
                SentAt = sentAt
            };
        }
    }
}
