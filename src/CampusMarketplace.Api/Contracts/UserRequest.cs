namespace CampusMarketplace.Api.Contracts
{
    public sealed record UserItemDto(Guid Id, string Email, string FirstName, string LastName, string Campus, string? PhoneNumber, string? Bio, bool IsActive, DateTime CreatedAt);

    public sealed record UserSummaryDto(Guid Id, string FirstName, string LastName, string Campus);

    public sealed record CreateUserRequest(string Email, string FirstName, string LastName, string Campus, string? PhoneNumber, string? Bio);

    public sealed record UpdateUserRequest(string FirstName, string LastName, string Campus, string? PhoneNumber, string? Bio);
}
