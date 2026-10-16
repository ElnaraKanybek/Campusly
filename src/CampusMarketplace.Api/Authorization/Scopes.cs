namespace CampusMarketplace.Api.Authorization
{
    // OAuth2 scopes issued by the identity provider for the campusly-api audience.
    // Each scope has a policy of the same name; see AuthenticationSetup.AddCampuslyAuthorization.
    public static class Scopes
    {
        public const string UsersRead = "users.read";
        public const string UsersWrite = "users.write";
        public const string ListingsWrite = "listings.write";
        public const string InventoryWrite = "inventory.write";
        public const string MessagesRead = "messages.read";
        public const string MessagesWrite = "messages.write";
        public const string CatalogAdmin = "catalog.admin";

        public static readonly string[] All = [UsersRead, UsersWrite, ListingsWrite, InventoryWrite, MessagesRead, MessagesWrite, CatalogAdmin];
    }
}
