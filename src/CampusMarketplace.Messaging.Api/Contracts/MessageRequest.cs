namespace CampusMarketplace.Messaging.Api.Contracts
{
    public sealed record MessageItemDto(Guid Id, Guid ConversationId, Guid SenderId, string Body, DateTime SentAt, DateTime? ReadAt);

    public sealed record SendMessageRequest(string Body);
}
