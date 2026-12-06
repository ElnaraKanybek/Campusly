namespace CampusMarketplace.TestSupport
{
    // Smallest files that satisfy ProfilePictureRules, padded to a chosen size, plus the malformed variants the rules must reject.
    public static class TestImages
    {
        public static byte[] Jpeg(int size = 256, byte fill = 0x11)
        {
            var bytes = new byte[Math.Max(size, 8)];
            Array.Fill(bytes, fill);
            bytes[0] = 0xFF;
            bytes[1] = 0xD8;
            bytes[2] = 0xFF;
            bytes[^2] = 0xFF;
            bytes[^1] = 0xD9;
            return bytes;
        }

        public static byte[] Png(int size = 256, byte fill = 0x22)
        {
            var bytes = new byte[Math.Max(size, 45)];
            Array.Fill(bytes, fill);
            new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(bytes, 0);
            new byte[] { 0x00, 0x00, 0x00, 0x0D }.CopyTo(bytes, 8);
            "IHDR"u8.ToArray().CopyTo(bytes, 12);
            new byte[] { 0x00, 0x00, 0x00, 0x10, 0x00, 0x00, 0x00, 0x10 }.CopyTo(bytes, 16);
            new byte[] { 0x00, 0x00, 0x00, 0x00, 0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82 }.CopyTo(bytes, bytes.Length - 12);
            return bytes;
        }

        public static byte[] Webp(int size = 256, byte fill = 0x33)
        {
            var bytes = new byte[Math.Max(size, 20)];
            Array.Fill(bytes, fill);
            "RIFF"u8.ToArray().CopyTo(bytes, 0);
            BitConverter.GetBytes(bytes.Length - 8).CopyTo(bytes, 4);
            "WEBP"u8.ToArray().CopyTo(bytes, 8);
            "VP8 "u8.ToArray().CopyTo(bytes, 12);
            return bytes;
        }

        // Right signature, but cut off before the end marker: what a truncated or tampered upload looks like.
        public static byte[] TruncatedJpeg()
        {
            var bytes = Jpeg();
            bytes[^1] = 0x00;
            return bytes;
        }

        public static byte[] TruncatedPng()
        {
            return Png()[..64];
        }

        // Valid PNG header and trailer, but a zero-sized image.
        public static byte[] ZeroSizePng()
        {
            var bytes = Png();
            Array.Clear(bytes, 16, 8);
            return bytes;
        }

        public static byte[] WebpWithWrongRiffSize()
        {
            var bytes = Webp();
            BitConverter.GetBytes(bytes.Length + 100).CopyTo(bytes, 4);
            return bytes;
        }

        // A script or an executable renamed to .jpg, with no image signature at all.
        public static byte[] NotAnImage()
        {
            return System.Text.Encoding.UTF8.GetBytes("<html><script>alert('xss')</script></html>");
        }
    }
}
