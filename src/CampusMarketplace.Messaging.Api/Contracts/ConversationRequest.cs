namespace CampusMarketplace.Messaging.Api.Contracts
{
    public sealed record ConversationItemDto(Guid Id, Guid ListingId, Guid BuyerId, Guid SellerId, DateTime CreatedAt, DateTime LastMessageAt, int UnreadCount);

    public sealed record StartConversationRequest(Guid ListingId, string? InitialMessage);

}
