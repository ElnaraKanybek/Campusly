using CampusMarketplace.Api.DTOs;
using CampusMarketplace.Api.Exceptions;
using CampusMarketplace.Api.Models;
using CampusMarketplace.Api.Repositories;
using Microsoft.EntityFrameworkCore;

namespace CampusMarketplace.Api.Services
{
    public sealed class ConversationService(
        IConversationRepository conversations,
        IMessageRepository messages,
        IListingService listingService,
        IUserService userService) : IConversationService
    {
        private const int MaxBodyLength = 2000;

        public async Task<List<ConversationWithUnread>> GetForUser(Guid? userId)
        {
            var user = RequireUserId(userId);
            return await conversations.GetForUser(user);
        }

        public async Task<ConversationWithUnread?> GetById(Guid id, Guid? userId)
        {
            var conversation = await conversations.GetById(id);
            if (conversation is null)
            {
                return null;
            }

            if (userId is null || userId == Guid.Empty)
            {
                return new ConversationWithUnread { Conversation = conversation, UnreadCount = 0 };
            }

            EnsureParticipant(conversation, userId.Value);
            return new ConversationWithUnread
            {
                Conversation = conversation,
                UnreadCount = await messages.CountUnread(id, userId.Value)
            };
        }

        public async Task<(Conversation Conversation, bool Created)> Start(StartConversationRequest request)
        {
            Validate(request);

            var listing = await listingService.GetById(request.ListingId)
                ?? throw new NotFoundException($"Listing {request.ListingId} does not exist.");

            if (await userService.GetById(request.BuyerId) is null)
            {
                throw new NotFoundException($"Buyer {request.BuyerId} does not exist.");
            }

            if (request.BuyerId == listing.SellerId)
            {
                throw new InvalidOperationException("Sellers cannot start a conversation about their own listing.");
            }

            var now = DateTime.UtcNow;
            var existing = await conversations.GetByListingAndBuyer(request.ListingId, request.BuyerId);
            if (existing is not null)
            {
                if (!string.IsNullOrWhiteSpace(request.InitialMessage))
                {
                    await messages.Add(NewMessage(existing.Id, request.BuyerId, request.InitialMessage, now));
                    existing.LastMessageAt = now;
                    await conversations.Update(existing);
                }

                return (existing, false);
            }

            var conversation = new Conversation
            {
                Id = Guid.NewGuid(),
                ListingId = request.ListingId,
                BuyerId = request.BuyerId,
                SellerId = listing.SellerId,
                CreatedAt = now,
                LastMessageAt = now
            };

            if (!string.IsNullOrWhiteSpace(request.InitialMessage))
            {
                conversation.Messages.Add(NewMessage(conversation.Id, request.BuyerId, request.InitialMessage, now));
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

        public async Task<List<Message>?> Messages(Guid id, Guid? userId, int page, int pageSize)
        {
            var user = RequireUserId(userId);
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

            EnsureParticipant(conversation, user);
            return await messages.GetPage(id, page, pageSize);
        }

        public async Task<Message?> Send(Guid id, SendMessageRequest request)
        {
            ValidateBody(request.Body);

            var conversation = await conversations.GetById(id);
            if (conversation is null)
            {
                return null;
            }

            EnsureParticipant(conversation, request.SenderId);

            var now = DateTime.UtcNow;
            var message = NewMessage(id, request.SenderId, request.Body, now);
            await messages.Add(message);

            conversation.LastMessageAt = now;
            await conversations.Update(conversation);
            return message;
        }

        public async Task<bool> MarkRead(Guid id, MarkReadRequest request)
        {
            var conversation = await conversations.GetById(id);
            if (conversation is null)
            {
                return false;
            }

            EnsureParticipant(conversation, request.ReaderId);
            await messages.MarkRead(id, request.ReaderId, DateTime.UtcNow);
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

        private static void EnsureParticipant(Conversation conversation, Guid userId)
        {
            if (userId != conversation.BuyerId && userId != conversation.SellerId)
            {
                throw new ForbiddenException("User is not a participant in this conversation.");
            }
        }

        private static Guid RequireUserId(Guid? userId)
        {
            if (userId is null || userId == Guid.Empty)
            {
                throw new InvalidOperationException("userId is required.");
            }

            return userId.Value;
        }

        private static void Validate(StartConversationRequest request)
        {
            if (request.ListingId == Guid.Empty)
            {
                throw new InvalidOperationException("ListingId is required.");
            }

            if (request.BuyerId == Guid.Empty)
            {
                throw new InvalidOperationException("BuyerId is required.");
            }

            if (request.InitialMessage is not null && request.InitialMessage.Trim().Length > MaxBodyLength)
            {
                throw new InvalidOperationException($"InitialMessage cannot exceed {MaxBodyLength} characters.");
            }
        }

        private static void ValidateBody(string body)
        {
            if (string.IsNullOrWhiteSpace(body) || body.Trim().Length > MaxBodyLength)
            {
                throw new InvalidOperationException($"Body must be between 1 and {MaxBodyLength} characters.");
            }
        }
    }
}
