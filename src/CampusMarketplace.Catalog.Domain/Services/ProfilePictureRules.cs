namespace CampusMarketplace.Catalog.Domain.Services
{
    // Profile pictures are private to their owner and re-served to every device, so they get a stricter
    // check than listing photos: besides the type signature the file must be structurally complete.
    public static class ProfilePictureRules
    {
        public const long DefaultMaxBytes = 2 * 1024 * 1024;
        public const int SignatureLength = 12;

        private static readonly Dictionary<string, string> Extensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ["image/jpeg"] = ".jpg",
            ["image/png"] = ".png",
            ["image/webp"] = ".webp"
        };

        private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        private static readonly byte[] PngEnd = [0x00, 0x00, 0x00, 0x00, 0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82];

        public static string NormalizeContentType(string? contentType)
        {
            return (contentType ?? string.Empty).Split(';')[0].Trim().ToLowerInvariant();
        }

        public static void ValidateContentType(string contentType, IReadOnlyCollection<string> configuredTypes)
        {
            if (!Extensions.ContainsKey(contentType) || !configuredTypes.Contains(contentType, StringComparer.OrdinalIgnoreCase))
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

        public static void Validate(string contentType, long maxBytes, ReadOnlySpan<byte> content)
        {
            ValidateSize(content.Length, maxBytes);

            var header = content[..Math.Min(content.Length, SignatureLength)];
            if (!MatchesSignature(contentType, header) || !IsWellFormed(contentType, content))
            {
                throw new InvalidOperationException($"The file content is not a valid {contentType} image.");
            }
        }

        public static bool IsWellFormed(string contentType, ReadOnlySpan<byte> content)
        {
            return contentType switch
            {
                "image/jpeg" => content.Length >= 4 && content[^2] == 0xFF && content[^1] == 0xD9,
                "image/png" => IsWellFormedPng(content),
                "image/webp" => IsWellFormedWebp(content),
                _ => false
            };
        }

        private static bool IsWellFormedPng(ReadOnlySpan<byte> content)
        {
            // Signature, then an IHDR chunk (length 13) with a non-zero size, and a closing IEND chunk.
            if (content.Length < PngSignature.Length + 25 + PngEnd.Length
                || !content[..PngSignature.Length].SequenceEqual(PngSignature)
                || !content[12..16].SequenceEqual("IHDR"u8))
            {
                return false;
            }

            var width = ReadUInt32BigEndian(content[16..20]);
            var height = ReadUInt32BigEndian(content[20..24]);
            return width > 0 && height > 0 && content[^PngEnd.Length..].SequenceEqual(PngEnd);
        }

        private static bool IsWellFormedWebp(ReadOnlySpan<byte> content)
        {
            // The RIFF size field must account for exactly the bytes present, and the first chunk must be a WebP one.
            if (content.Length < 20)
            {
                return false;
            }

            var declared = (long)content[4] | (long)content[5] << 8 | (long)content[6] << 16 | (long)content[7] << 24;
            var chunk = content[12..16];
            return declared == content.Length - 8
                && (chunk.SequenceEqual("VP8 "u8) || chunk.SequenceEqual("VP8L"u8) || chunk.SequenceEqual("VP8X"u8));
        }

        private static uint ReadUInt32BigEndian(ReadOnlySpan<byte> bytes)
        {
            return (uint)(bytes[0] << 24 | bytes[1] << 16 | bytes[2] << 8 | bytes[3]);
        }
    }
}
