namespace CampusMarketplace.Listings.Domain.Services
{
    public static class MediaRules
    {
        // Enough bytes to tell JPEG, PNG and WebP apart: WebP needs "RIFF" plus size plus "WEBP".
        public const int SignatureLength = 12;
        public const int MaxOriginalNameLength = 255;

        private static readonly Dictionary<string, string> Extensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ["image/jpeg"] = ".jpg",
            ["image/png"] = ".png",
            ["image/webp"] = ".webp"
        };

        public static string NormalizeContentType(string? contentType)
        {
            return (contentType ?? string.Empty).Split(';')[0].Trim().ToLowerInvariant();
        }

        public static bool IsAllowedContentType(string contentType)
        {
            return Extensions.ContainsKey(contentType);
        }

        // The configured list can only narrow the built-in one: a type needs a known extension and signature.
        public static void ValidateContentType(string contentType, IReadOnlyCollection<string> configuredTypes)
        {
            if (!IsAllowedContentType(contentType) || !configuredTypes.Contains(contentType, StringComparer.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"Content type '{contentType}' is not allowed. Allowed: {string.Join(", ", configuredTypes)}.");
            }
        }

        public static string ExtensionFor(string contentType)
        {
            return Extensions.TryGetValue(contentType, out var extension)
                ? extension
                : throw new InvalidOperationException($"Content type '{contentType}' is not allowed.");
        }

        public static bool MatchesSignature(string contentType, ReadOnlySpan<byte> header)
        {
            return contentType switch
            {
                "image/jpeg" => header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
                "image/png" => header.Length >= 4 && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47,
                "image/webp" => header.Length >= 12 && header[..4].SequenceEqual("RIFF"u8) && header[8..12].SequenceEqual("WEBP"u8),
                _ => false
            };
        }

        public static void ValidateSize(long length, long maxBytes)
        {
            if (length == 0)
            {
                throw new InvalidOperationException("The file is empty.");
            }

            if (length > maxBytes)
            {
                throw new InvalidOperationException($"The file exceeds the maximum size of {maxBytes} bytes.");
            }
        }

        public static void ValidateOrder(IReadOnlyCollection<Guid> existingIds, IReadOnlyList<Guid>? orderedIds)
        {
            var ordered = orderedIds ?? [];
            if (ordered.Count != existingIds.Count || ordered.Distinct().Count() != ordered.Count || !ordered.All(existingIds.Contains))
            {
                throw new InvalidOperationException("OrderedIds must contain each image of the listing exactly once.");
            }
        }

        public static string OriginalName(string? fileName)
        {
            // Browsers may send a full client path; keep only the last segment.
            var name = (fileName ?? string.Empty).Split('/', '\\').Last().Trim();
            if (name.Length == 0)
            {
                return "upload";
            }

            return name.Length > MaxOriginalNameLength ? name[..MaxOriginalNameLength] : name;
        }
    }
}
