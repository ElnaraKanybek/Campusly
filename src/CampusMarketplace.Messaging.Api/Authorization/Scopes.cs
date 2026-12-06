using System.Security.Claims;

namespace CampusMarketplace.Messaging.Api.Authorization
{
    // One named policy per OAuth scope registered on the `campusly` realm. Policy name == scope name,
    // so endpoints read as [Authorize(Policy = Scopes.ListingsWrite)].
    public static class Scopes
    {
        public const string ClaimType = "scope";

        public const string UsersRead = "users.read";
        public const string UsersWrite = "users.write";
        public const string ListingsWrite = "listings.write";
        public const string InventoryWrite = "inventory.write";
        public const string MessagesRead = "messages.read";
        public const string MessagesWrite = "messages.write";
        public const string CatalogAdmin = "catalog.admin";

        public static readonly IReadOnlyList<string> All =
        [
            UsersRead,
            UsersWrite,
            ListingsWrite,
            InventoryWrite,
            MessagesRead,
            MessagesWrite,
            CatalogAdmin
        ];

        // Keycloak sends one space-separated `scope` claim; other issuers send one claim per scope. Accept both.
        public static bool HasScope(ClaimsPrincipal user, string scope)
        {
            return user.FindAll(ClaimType)
                .SelectMany(claim => claim.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                .Contains(scope, StringComparer.Ordinal);
        }
    }
}
