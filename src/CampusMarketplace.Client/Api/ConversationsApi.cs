using CampusMarketplace.Client.Models;
using CampusMarketplace.Client.Services;

namespace CampusMarketplace.Client.Api
{
    public interface IConversationsApi
    {
        Task<ApiResult<List<ConversationItem>>> GetAll();
        Task<ApiResult<ConversationItem>> Get(Guid id);

        // 201 for a new conversation, 200 when the buyer already had one about this listing.
        Task<ApiResult<ConversationItem>> Start(Guid listingId, string? initialMessage);
        Task<ApiResult<List<MessageItem>>> Messages(Guid id, int page, int pageSize);
        Task<ApiResult<MessageItem>> Send(Guid id, string body);
        Task<ApiResult<object>> MarkRead(Guid id);
    }

    public sealed class ConversationsApi(ApiClient client) : IConversationsApi
    {
        public Task<ApiResult<List<ConversationItem>>> GetAll()
        {
            return client.GetResult<List<ConversationItem>>("api/conversations");
        }

        public Task<ApiResult<ConversationItem>> Get(Guid id)
        {
            return client.GetResult<ConversationItem>($"api/conversations/{id}");
        }

        public Task<ApiResult<ConversationItem>> Start(Guid listingId, string? initialMessage)
        {
            return client.PostResult<StartConversationBody, ConversationItem>("api/conversations", new StartConversationBody(listingId, initialMessage));
        }

        public Task<ApiResult<List<MessageItem>>> Messages(Guid id, int page, int pageSize)
        {
            return client.GetResult<List<MessageItem>>($"api/conversations/{id}/messages?page={page}&pageSize={pageSize}");
        }

        public Task<ApiResult<MessageItem>> Send(Guid id, string body)
        {
            return client.PostResult<SendMessageBody, MessageItem>($"api/conversations/{id}/messages", new SendMessageBody(body));
        }

        public Task<ApiResult<object>> MarkRead(Guid id)
        {
            return client.PostResult<object>($"api/conversations/{id}/read");
        }
    }
}
