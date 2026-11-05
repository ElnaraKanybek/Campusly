namespace CampusMarketplace.Client.Pages.Profile
{
    // Deliberately no validation attributes: the field limits are only hinted in the HTML (maxlength),
    // and the API stays the single authority, so its own 400 message is what the user sees.
    public sealed class ProfileForm
    {
        public string? FirstName { get; set; }

        public string? LastName { get; set; }

        public string? Campus { get; set; }

        public string? PhoneNumber { get; set; }

        public string? Bio { get; set; }
    }
}
