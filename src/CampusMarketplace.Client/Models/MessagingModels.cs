namespace CampusMarketplace.Client.Models
{
    // Mirrors of the published Messaging DTOs. None of the request shapes carries a buyer, sender or reader id:
    // the API takes the caller from the access token.
    public sealed record ConversationItem(Guid Id, Guid ListingId, Guid BuyerId, Guid SellerId, DateTime CreatedAt, DateTime LastMessageAt, int UnreadCount);

    public sealed record MessageItem(Guid Id, Guid ConversationId, Guid SenderId, string Body, DateTime SentAt, DateTime? ReadAt);

    public sealed record StartConversationBody(Guid ListingId, string? InitialMessage);

    public sealed record SendMessageBody(string Body);
}
