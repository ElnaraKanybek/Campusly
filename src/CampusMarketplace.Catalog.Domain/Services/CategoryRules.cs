using System.Text;

namespace CampusMarketplace.Catalog.Domain.Services
{
    public static class CategoryRules
    {
        public static void Validate(string name, string? description)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new InvalidOperationException("Name is required.");
            }

            var trimmed = name.Trim();
            if (trimmed.Length < 2 || trimmed.Length > 50)
            {
                throw new InvalidOperationException("Name must be between 2 and 50 characters.");
            }

            if (description is not null && description.Trim().Length > 250)
            {
                throw new InvalidOperationException("Description cannot exceed 250 characters.");
            }

            if (GenerateSlug(trimmed).Length == 0)
            {
                throw new InvalidOperationException("Name must contain at least one letter or digit.");
            }
        }

        public static string GenerateSlug(string name)
        {
            var builder = new StringBuilder();
            foreach (var character in name.ToLowerInvariant())
            {
                if (char.IsAsciiLetterOrDigit(character))
                {
                    builder.Append(character);
                }
                else if (builder.Length > 0 && builder[^1] != '-')
                {
                    // Any other character, accented letters included, ends the current word.
                    builder.Append('-');
                }
            }

            return builder.ToString().Trim('-');
        }
    }
}
