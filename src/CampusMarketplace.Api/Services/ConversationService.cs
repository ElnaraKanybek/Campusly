using CampusMarketplace.Api.Contracts;
using CampusMarketplace.Data.Repositories;
using CampusMarketplace.Domain.Entities;
using CampusMarketplace.Domain.Exceptions;
using CampusMarketplace.Domain.Services;
using Microsoft.EntityFrameworkCore;

namespace CampusMarketplace.Api.Services
{
    public sealed class ConversationService(
        IConversationRepository conversations,
        IMessageRepository messages,
        IListingService listingService,
        IUserService userService) : IConversationService
    {
        public async Task<List<ConversationWithUnread>> GetForCurrentUser()
        {
            var user = await userService.RequireCurrent();
            return await conversations.GetForUser(user.Id);
        }

        public async Task<ConversationWithUnread?> GetById(Guid id)
        {
            var user = await userService.RequireCurrent();
            var conversation = await conversations.GetById(id);
            if (conversation is null)
            {
                return null;
            }

            ConversationRules.EnsureParticipant(conversation, user.Id);
            return new ConversationWithUnread
            {
                Conversation = conversation,
                UnreadCount = await messages.CountUnread(id, user.Id)
            };
        }

        public async Task<(Conversation Conversation, bool Created)> Start(StartConversationRequest request)
        {
            var buyer = await userService.RequireCurrent();
            ConversationRules.ValidateStart(request.ListingId, buyer.Id, request.InitialMessage);

            var listing = await listingService.GetById(request.ListingId)
                ?? throw new NotFoundException($"Listing {request.ListingId} does not exist.");

            if (buyer.Id == listing.SellerId)
            {
                throw new InvalidOperationException("Sellers cannot start a conversation about their own listing.");
            }

            var now = DateTime.UtcNow;
            var existing = await conversations.GetByListingAndBuyer(request.ListingId, buyer.Id);
            if (existing is not null)
            {
                if (!string.IsNullOrWhiteSpace(request.InitialMessage))
                {
                    await messages.Add(NewMessage(existing.Id, buyer.Id, request.InitialMessage, now));
                    existing.LastMessageAt = now;
                    await conversations.Update(existing);
                }

                return (existing, false);
            }

            var conversation = new Conversation
            {
                Id = Guid.NewGuid(),
                ListingId = request.ListingId,
                BuyerId = buyer.Id,
                SellerId = listing.SellerId,
                CreatedAt = now,
                LastMessageAt = now
            };

            if (!string.IsNullOrWhiteSpace(request.InitialMessage))
            {
                conversation.Messages.Add(NewMessage(conversation.Id, buyer.Id, request.InitialMessage, now));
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
            var user = (await userService.RequireCurrent()).Id;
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

            ConversationRules.EnsureParticipant(conversation, user);
            return await messages.GetPage(id, page, pageSize);
        }

        public async Task<Message?> Send(Guid id, SendMessageRequest request)
        {
            ConversationRules.ValidateBody(request.Body);
            var sender = await userService.RequireCurrent();

            var conversation = await conversations.GetById(id);
            if (conversation is null)
            {
                return null;
            }

            ConversationRules.EnsureParticipant(conversation, sender.Id);

            var now = DateTime.UtcNow;
            var message = NewMessage(id, sender.Id, request.Body, now);
            await messages.Add(message);

            conversation.LastMessageAt = now;
            await conversations.Update(conversation);
            return message;
        }

        public async Task<bool> MarkRead(Guid id)
        {
            var reader = await userService.RequireCurrent();
            var conversation = await conversations.GetById(id);
            if (conversation is null)
            {
                return false;
            }

            ConversationRules.EnsureParticipant(conversation, reader.Id);
            await messages.MarkRead(id, reader.Id, DateTime.UtcNow);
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
